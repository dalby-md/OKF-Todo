using Photino.NET;
using Photino.NET.Server;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Photino.Okf_Todo.Bridge;
using Photino.Okf_Todo.Data;
using Photino.Okf_Todo.Mcp;
using Photino.Okf_Todo.Services;
using System.Drawing;
using System.Security.Cryptography;
using System.Text;

namespace Photino.Okf_Todo
{
    internal class Program
    {
        internal const string DefaultSingleInstanceMutexName = "OkfTodoSingleInstance";
        private static readonly Size DefaultWindowSize = new(1280, 800);

        [STAThread]
        static void Main(string[] args)
        {
            if (EF.IsDesignTime)
            {
                return;
            }

            var isOkfCommandMode = args.Any(argument => string.Equals(
                argument,
                "--okf-command",
                StringComparison.OrdinalIgnoreCase));
            var isMcpMode = args.Any(argument => string.Equals(
                argument,
                "--mcp",
                StringComparison.OrdinalIgnoreCase));
            if (isOkfCommandMode && isMcpMode)
            {
                throw new ArgumentException("--okf-command and --mcp cannot be used together.");
            }

            Directory.SetCurrentDirectory(AppContext.BaseDirectory);
            var databasePath = isMcpMode
                ? ResolveMcpDatabasePath(args)
                : ResolveDatabasePath(args, isOkfCommandMode, createDirectory: isOkfCommandMode);

            using var singleInstanceMutex = CreateSingleInstanceMutex(
                isOkfCommandMode || isMcpMode,
                databasePath,
                out var isFirstInstance);
            if (!isFirstInstance)
            {
                return;
            }

            if (!isMcpMode && !isOkfCommandMode)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
            }

            var preferencesPath = ResolvePreferencesPath(args);

            if (isMcpMode)
            {
                McpServerRunner.RunAsync(databasePath).GetAwaiter().GetResult();
                return;
            }

            using var services = CreateServices(isOkfCommandMode, databasePath, preferencesPath);
            var startupLogger = services.GetRequiredService<ILogger<Program>>();
            startupLogger.LogInformation("Starting OKF Todo from {BaseDirectory}", AppContext.BaseDirectory);
            PendingDatabaseOperationApplier.Apply(databasePath, startupLogger);

            using (var scope = services.CreateScope())
            {
                var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

                try
                {
                    logger.LogInformation("Applying pending SQLite database migrations.");
                    MigrateDatabase(scope.ServiceProvider);
                    logger.LogInformation("SQLite database is ready at {DatabasePath}.", databasePath);
                    logger.LogInformation("Seeding lookup values.");
                    scope.ServiceProvider.GetRequiredService<LookupSeedService>()
                        .SeedAsync()
                        .GetAwaiter()
                        .GetResult();
                    logger.LogInformation("Ensuring at least one task list exists.");
                    scope.ServiceProvider.GetRequiredService<TaskListService>()
                        .EnsureDefaultListAsync()
                        .GetAwaiter()
                        .GetResult();

                    if (args.Any(argument => string.Equals(
                        argument,
                        "--seed-sample-tasks",
                        StringComparison.OrdinalIgnoreCase)))
                    {
                        var result = scope.ServiceProvider.GetRequiredService<SampleDataSeeder>()
                            .SeedAsync()
                            .GetAwaiter()
                            .GetResult();
                        logger.LogInformation(
                            "Sample-data command completed with {TaskCount} tasks.",
                            result.TaskCount);
                        return;
                    }
                }
                catch (Exception exception)
                {
                    logger.LogError(exception, "Database initialization failed.");
                    throw;
                }
            }

            if (isOkfCommandMode)
            {
                RunOkfCommand(services, startupLogger);
                return;
            }

            var mcpConfiguration = services
                .GetRequiredService<McpClientConfigurationService>()
                .EnsureConfiguration();
            startupLogger.LogInformation(
                "MCP client configuration is ready at {McpConfigPath} for {McpLaunchDescription}.",
                mcpConfiguration.Path,
                mcpConfiguration.LaunchDescription);

            PhotinoServer
                .CreateStaticFileServer(args, out string baseUrl)
                .RunAsync();

            string readinessUrl = $"{baseUrl}/index.html";
            WaitForStaticFileServerAsync(readinessUrl, startupLogger).GetAwaiter().GetResult();

            string appUrl = $"{readinessUrl}?v={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";
            startupLogger.LogInformation("Loading UI from {AppUrl}", appUrl);

            var windowPreference = LoadWindowPreference(services, startupLogger);
            var window = new PhotinoWindow()
                .SetTitle("OKF Todo")
                .SetUseOsDefaultSize(false)
                .SetSize(GetStartupWindowSize(windowPreference))
                .SetResizable(true)
                .RegisterCustomSchemeHandler(
                    "app",
                    (object sender, string scheme, string url, out string contentType) =>
                        OpenCustomSchemeStream(services, startupLogger, url, out contentType))
                .RegisterWebMessageReceivedHandler(
                    (object? sender, string message) =>
                    {
                        if (sender is not PhotinoWindow window)
                        {
                            return;
                        }

                        _ = Task.Run(async () =>
                        {
                            var handler = services.GetRequiredService<BridgeMessageHandler>();
                            var response = await handler.HandleAsync(message);
                            window.Invoke(() => window.SendWebMessage(response));
                        });
                    });

            if (OperatingSystem.IsWindows())
            {
                window.SetIconFile(Path.Combine(AppContext.BaseDirectory, "wwwroot", "favicon.ico"));
            }

            services.GetRequiredService<PhotinoFileSavePicker>().Attach(window);
            services.GetRequiredService<ApplicationLifetimeService>().Attach(window);
            var automaticBackupCoordinator = services.GetRequiredService<AutomaticBackupCoordinator>();

            ApplyStartupWindowPlacement(window, windowPreference);
            window.RegisterWindowCreatedHandler((_, _) =>
                services.GetRequiredService<WindowPlacementService>().EnsureVisible(window));
            window.WindowClosing += (_, _) =>
            {
                SaveWindowPreference(services, startupLogger, window);
                automaticBackupCoordinator.RunWindowClosingBackup();
                return false;
            };
            window.Load(appUrl);
            automaticBackupCoordinator.Start();

            window.WaitForClose();
        }

        private static Mutex? CreateSingleInstanceMutex(
            bool bypass,
            string databasePath,
            out bool isFirstInstance)
        {
            if (bypass)
            {
                isFirstInstance = true;
                return null;
            }

            var mutexName = GetSingleInstanceMutexName(databasePath);
            return new Mutex(true, mutexName, out isFirstInstance);
        }

        internal static string GetSingleInstanceMutexName(
            string databasePath,
            string? defaultDatabasePath = null,
            bool? caseInsensitivePaths = null)
        {
            var ignoreCase = caseInsensitivePaths
                ?? (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS());
            var normalizedTarget = NormalizePathForMutex(databasePath, ignoreCase);
            var resolvedDefault = defaultDatabasePath ?? DatabasePathProvider.GetDatabasePath();
            var normalizedDefault = NormalizePathForMutex(resolvedDefault, ignoreCase);

            if (string.Equals(normalizedTarget, normalizedDefault, StringComparison.Ordinal))
            {
                return DefaultSingleInstanceMutexName;
            }

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedTarget)));
            return $"{DefaultSingleInstanceMutexName}_{hash}";
        }

        private static string NormalizePathForMutex(string path, bool ignoreCase)
        {
            var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
            return ignoreCase ? fullPath.ToUpperInvariant() : fullPath;
        }

        internal static string ResolveDatabasePath(
            string[] args,
            bool isOkfCommandMode,
            bool createDirectory = true)
        {
            var optionName = isOkfCommandMode
                ? "--okf-database-path"
                : "--database-path";
            var optionIndexes = args
                .Select((argument, index) => new { Argument = argument, Index = index })
                .Where(item => string.Equals(item.Argument, optionName, StringComparison.OrdinalIgnoreCase))
                .Select(item => item.Index)
                .ToList();

            if (optionIndexes.Count == 0)
            {
                return DatabasePathProvider.GetDatabasePath();
            }

            if (optionIndexes.Count != 1 || optionIndexes[0] + 1 >= args.Length)
            {
                throw new ArgumentException($"{optionName} requires exactly one absolute file path.");
            }

            var databasePath = args[optionIndexes[0] + 1];
            if (string.IsNullOrWhiteSpace(databasePath) || !Path.IsPathFullyQualified(databasePath))
            {
                throw new ArgumentException($"{optionName} requires an absolute file path.");
            }

            var fullPath = Path.GetFullPath(databasePath);
            var directory = Path.GetDirectoryName(fullPath)
                ?? throw new ArgumentException($"{optionName} requires a file path with a parent directory.");
            if (createDirectory)
            {
                Directory.CreateDirectory(directory);
            }

            return fullPath;
        }

        internal static string? ResolvePreferencesPath(string[] args)
        {
            const string optionName = "--preferences-path";
            var optionIndexes = args
                .Select((argument, index) => new { Argument = argument, Index = index })
                .Where(item => string.Equals(item.Argument, optionName, StringComparison.OrdinalIgnoreCase))
                .Select(item => item.Index)
                .ToList();

            if (optionIndexes.Count == 0)
            {
                return null;
            }

            if (optionIndexes.Count != 1 || optionIndexes[0] + 1 >= args.Length)
            {
                throw new ArgumentException($"{optionName} requires exactly one absolute file path.");
            }

            var preferencesPath = args[optionIndexes[0] + 1];
            if (string.IsNullOrWhiteSpace(preferencesPath) || !Path.IsPathFullyQualified(preferencesPath))
            {
                throw new ArgumentException($"{optionName} requires an absolute file path.");
            }

            var fullPath = Path.GetFullPath(preferencesPath);
            var directory = Path.GetDirectoryName(fullPath)
                ?? throw new ArgumentException($"{optionName} requires a file path with a parent directory.");
            Directory.CreateDirectory(directory);
            return fullPath;
        }

        private static string ResolveMcpDatabasePath(string[] args)
        {
            const string optionName = "--database-path";
            var optionIndexes = args
                .Select((argument, index) => new { Argument = argument, Index = index })
                .Where(item => string.Equals(item.Argument, optionName, StringComparison.OrdinalIgnoreCase))
                .Select(item => item.Index)
                .ToList();

            if (optionIndexes.Count == 0)
            {
                return DatabasePathProvider.GetDatabasePath();
            }

            if (optionIndexes.Count != 1 || optionIndexes[0] + 1 >= args.Length)
            {
                throw new ArgumentException($"{optionName} requires exactly one file path.");
            }

            var databasePath = args[optionIndexes[0] + 1];
            if (string.IsNullOrWhiteSpace(databasePath))
            {
                throw new ArgumentException($"{optionName} requires a file path.");
            }

            var fullPath = Path.GetFullPath(databasePath);
            var directory = Path.GetDirectoryName(fullPath)
                ?? throw new ArgumentException($"{optionName} requires a file path with a parent directory.");
            Directory.CreateDirectory(directory);
            return fullPath;
        }

        private static void RunOkfCommand(IServiceProvider services, ILogger logger)
        {
            var requestJson = Console.In.ReadToEnd();
            if (string.IsNullOrWhiteSpace(requestJson))
            {
                logger.LogError("The --okf-command option requires one JSON command on standard input.");
                Environment.ExitCode = 2;
                return;
            }

            var result = services.GetRequiredService<OkfCommandRunner>()
                .RunAsync(requestJson)
                .GetAwaiter()
                .GetResult();

            Console.Out.WriteLineAsync(result.ResponseJson).GetAwaiter().GetResult();
            Environment.ExitCode = result.Succeeded ? 0 : 1;
        }

        private static WindowPreferenceDto LoadWindowPreference(IServiceProvider services, ILogger logger)
        {
            try
            {
                using var scope = services.CreateScope();
                return scope.ServiceProvider.GetRequiredService<AppPreferenceService>()
                    .GetWindowPreferenceAsync(CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Could not load window preference.");
                return new WindowPreferenceDto(null, null, null, null, true);
            }
        }

        private static void SaveWindowPreference(IServiceProvider services, ILogger logger, PhotinoWindow window)
        {
            try
            {
                var isMaximized = window.Maximized;
                var request = isMaximized
                    ? new WindowPreferenceSaveRequest(null, null, null, null, true)
                    : new WindowPreferenceSaveRequest(window.Left, window.Top, window.Width, window.Height, false);

                using var scope = services.CreateScope();
                scope.ServiceProvider.GetRequiredService<AppPreferenceService>()
                    .SaveWindowPreferenceAsync(request, CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Could not save window preference.");
            }
        }

        internal static Size GetStartupWindowSize(WindowPreferenceDto preference)
        {
            return preference is { Width: not null, Height: not null }
                ? new Size(preference.Width.Value, preference.Height.Value)
                : DefaultWindowSize;
        }

        private static void ApplyStartupWindowPlacement(PhotinoWindow window, WindowPreferenceDto preference)
        {
            ApplyStartupWindowPlacement(
                preference,
                location => window.SetLocation(location),
                () => window.Center(),
                maximized => window.SetMaximized(maximized));
        }

        internal static void ApplyStartupWindowPlacement(
            WindowPreferenceDto preference,
            Action<Point> setLocation,
            Action center,
            Action<bool> setMaximized)
        {
            if (preference is { Left: not null, Top: not null })
            {
                setLocation(new Point(preference.Left.Value, preference.Top.Value));
            }
            else
            {
                center();
            }

            if (preference.IsMaximized)
            {
                setMaximized(true);
            }
        }

        private static Stream OpenCustomSchemeStream(
            IServiceProvider services,
            ILogger logger,
            string url,
            out string contentType)
        {
            contentType = "text/plain";

            try
            {
                if (!TryGetImageId(url, out var imageId))
                {
                    logger.LogWarning("Rejected unsupported app custom scheme URL {Url}.", url);
                    return Stream.Null;
                }

                using var scope = services.CreateScope();
                var image = scope.ServiceProvider.GetRequiredService<ImageService>()
                    .GetRawAsync(imageId, CancellationToken.None)
                    .GetAwaiter()
                    .GetResult();

                contentType = image.MimeType;
                return new MemoryStream(image.ImageData, writable: false);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Could not serve custom scheme URL {Url}.", url);
                contentType = "text/plain";
                return Stream.Null;
            }
        }

        private static bool TryGetImageId(string url, out int imageId)
        {
            imageId = 0;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (!string.Equals(uri.Scheme, "app", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(uri.Host, "image", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var idText = uri.AbsolutePath.Trim('/');
            return int.TryParse(idText, out imageId);
        }

        private static void MigrateDatabase(IServiceProvider services)
        {
            var dbContext = services.GetRequiredService<AppDbContext>();
            dbContext.Database.Migrate();
        }

        private static async Task WaitForStaticFileServerAsync(string appUrl, ILogger logger)
        {
            using var httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(2)
            };

            Exception? lastException = null;

            for (var attempt = 1; attempt <= 20; attempt++)
            {
                try
                {
                    using var response = await httpClient.GetAsync(appUrl);
                    if (response.IsSuccessStatusCode)
                    {
                        logger.LogInformation("Static UI is ready at {AppUrl}.", appUrl);
                        return;
                    }

                    lastException = new InvalidOperationException(
                        $"Static UI returned HTTP {(int)response.StatusCode} {response.ReasonPhrase}.");
                }
                catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
                {
                    lastException = exception;
                }

                await Task.Delay(TimeSpan.FromMilliseconds(250));
            }

            throw new InvalidOperationException($"Static UI did not become ready at {appUrl}.", lastException);
        }

        private static ServiceProvider CreateServices(
            bool logToStandardError,
            string databasePath,
            string? preferencesPath = null)
        {
            var services = new ServiceCollection();

            services.AddLogging(builder =>
            {
                builder.AddSimpleConsole(options =>
                {
                    options.SingleLine = true;
                    options.TimestampFormat = "HH:mm:ss ";
                });
                builder.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
            });
            if (logToStandardError)
            {
                services.Configure<ConsoleLoggerOptions>(options =>
                    options.LogToStandardErrorThreshold = LogLevel.Trace);
            }
            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(DatabasePathProvider.CreateConnectionString(databasePath)));
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<HtmlSanitizerService>();
            services.AddSingleton<WindowPlacementService>();
            services.AddSingleton<IAppPreferencePathProvider>(new AppPreferencePathProvider(preferencesPath));
            services.AddSingleton<PhotinoFileSavePicker>();
            services.AddSingleton<IBackupDestinationPicker>(serviceProvider =>
                serviceProvider.GetRequiredService<PhotinoFileSavePicker>());
            services.AddSingleton<IDatabaseRestoreSourcePicker>(serviceProvider =>
                serviceProvider.GetRequiredService<PhotinoFileSavePicker>());
            services.AddSingleton<ITaskMarkdownExportDestinationPicker>(serviceProvider =>
                serviceProvider.GetRequiredService<PhotinoFileSavePicker>());
            services.AddSingleton<IAutomaticBackupDirectoryPicker>(serviceProvider =>
                serviceProvider.GetRequiredService<PhotinoFileSavePicker>());
            services.AddSingleton<ApplicationLifetimeService>();
            services.AddSingleton<IExternalLinkLauncher, SystemExternalLinkLauncher>();
            services.AddSingleton<ExternalLinkService>();
            services.AddSingleton(new McpClientConfigurationService(AppContext.BaseDirectory));
            services.AddSingleton(serviceProvider => new HelpRuntimeContextService(
                AppContext.BaseDirectory,
                databasePath,
                serviceProvider.GetRequiredService<McpClientConfigurationService>()));
            services.AddScoped<LookupSeedService>();
            services.AddScoped<TaskLifecycleService>();
            services.AddScoped<TaskListService>();
            services.AddScoped<TaskService>();
            services.AddScoped<TaskAttachmentService>();
            services.AddScoped<TaskChecklistService>();
            services.AddScoped<TaskRelationService>();
            services.AddScoped<AppPreferenceService>();
            services.AddScoped<IssueService>();
            services.AddScoped<ImageService>();
            services.AddScoped<DatabaseBackupService>();
            services.AddScoped<AutomaticBackupService>();
            services.AddSingleton<AutomaticBackupCoordinator>();
            services.AddScoped<DatabaseMaintenanceService>();
            services.AddScoped<TaskMarkdownExportService>();
            services.AddScoped<SampleDataSeeder>();
            services.AddScoped<SampleDataService>();
            services.AddSingleton<ApplicationCommandService>();
            services.AddSingleton<BridgeMessageHandler>();
            services.AddSingleton<OkfCommandRunner>();

            return services.BuildServiceProvider();
        }
    }
}
