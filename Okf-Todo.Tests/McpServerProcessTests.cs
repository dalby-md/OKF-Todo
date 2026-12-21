using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Photino.Okf_Todo.Data;
using Photino.Okf_Todo.Mcp;
using Photino.Okf_Todo.Services;

namespace Okf_Todo.Tests;

public sealed class McpServerProcessTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task McpServer_ListsToolsAndCreatesTaskWithTimelineEntry()
    {
        var testDirectory = Path.Combine(Path.GetTempPath(), "Okf-Todo.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testDirectory);
        var databasePath = Path.Combine(testDirectory, "mcp.db");
        Process? process = null;

        try
        {
            var (startInfo, serverOutputDirectory) = CreateServerStartInfo(databasePath);

            process = new Process { StartInfo = startInfo };
            Assert.True(process.Start());
            var standardErrorTask = process.StandardError.ReadToEndAsync();

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2025-06-18",
                    capabilities = new { },
                    clientInfo = new { name = "Okf-Todo.Tests", version = "1.0" }
                }
            });
            using var initialize = await ReadResponseAsync(process, 1);
            Assert.Equal("2.0", initialize.RootElement.GetProperty("jsonrpc").GetString());
            Assert.Equal(
                McpServerRunner.ServerInstructions,
                initialize.RootElement.GetProperty("result").GetProperty("instructions").GetString());

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                method = "notifications/initialized"
            });
            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 2,
                method = "tools/list"
            });

            using var toolsResponse = await ReadResponseAsync(process, 2);
            var advertisedTools = toolsResponse.RootElement
                .GetProperty("result")
                .GetProperty("tools")
                .EnumerateArray()
                .ToDictionary(
                    tool => tool.GetProperty("name").GetString()!,
                    tool => tool.Clone(),
                    StringComparer.Ordinal);
            var toolNames = advertisedTools.Keys.ToHashSet(StringComparer.Ordinal);
            Assert.Equal(
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "task_list",
                    "task_get_lookups",
                    "task_list_lists",
                    "task_get",
                    "task_get_context",
                    "task_create",
                    "task_update",
                    "task_patch",
                    "task_move_to_list",
                    "task_undo_list_move",
                    "task_get_timeline",
                    "task_add_comment",
                    "task_delete_comment",
                    "task_complete",
                    "task_cancel",
                    "task_reopen",
                    "task_set_starred",
                    "task_bulk_set_starred",
                    "task_set_waiting",
                    "task_clear_waiting",
                    "task_move_to_trash",
                    "task_restore_from_trash",
                    "task_checklist_list",
                    "task_checklist_add",
                    "task_checklist_update",
                    "task_checklist_set_completed",
                    "task_checklist_reorder",
                    "task_checklist_delete",
                    "task_relationship_options",
                    "task_relationship_list",
                    "task_relationship_add",
                    "task_relationship_delete",
                    "task_attachment_list",
                    "task_attachment_get",
                    "task_attachment_add",
                    "task_attachment_delete",
                    "task_list_create",
                    "task_list_rename",
                    "task_list_reorder",
                    "task_list_delete"
                },
                toolNames);

            var helpPath = Path.Combine(
                serverOutputDirectory,
                "wwwroot",
                "help",
                "mcp-server.md");
            var documentedTools = ReadDocumentedToolReference(helpPath);
            Assert.Equal(
                toolNames.OrderBy(name => name, StringComparer.Ordinal),
                documentedTools.Keys.OrderBy(name => name, StringComparer.Ordinal));

            foreach (var (name, tool) in advertisedTools)
            {
                var documented = documentedTools[name];
                var annotations = tool.GetProperty("annotations");
                var isReadOnly = annotations.GetProperty("readOnlyHint").GetBoolean();
                var isDestructive = annotations.GetProperty("destructiveHint").GetBoolean();
                if (isReadOnly)
                {
                    Assert.Equal("Read", documented.Mode);
                }
                else if (isDestructive)
                {
                    Assert.StartsWith("Destructive", documented.Mode, StringComparison.Ordinal);
                }
                else
                {
                    Assert.Equal("Write", documented.Mode);
                }

                Assert.False(string.IsNullOrWhiteSpace(documented.Purpose));
            }

            // MCP defines destructiveHint=false as "performs only additive updates".
            // Only tools that add new records may be non-destructive writes.
            var additiveWriteTools = advertisedTools
                .Where(entry =>
                {
                    var annotations = entry.Value.GetProperty("annotations");
                    return !annotations.GetProperty("readOnlyHint").GetBoolean()
                        && !annotations.GetProperty("destructiveHint").GetBoolean();
                })
                .Select(entry => entry.Key)
                .OrderBy(name => name, StringComparer.Ordinal);
            Assert.Equal(
                new[]
                {
                    "task_add_comment",
                    "task_attachment_add",
                    "task_checklist_add",
                    "task_create",
                    "task_list_create",
                    "task_relationship_add"
                },
                additiveWriteTools);

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 3,
                method = "tools/call",
                @params = new
                {
                    name = "task_create",
                    arguments = new
                    {
                        title = "Created through MCP",
                        taskTypeCode = "REQUEST",
                        taskPriorityCode = "NORMAL",
                        tags = new[] { "mcp" }
                    }
                }
            });
            using var createResponse = await ReadResponseAsync(process, 3);
            var createResult = createResponse.RootElement.GetProperty("result");
            Assert.False(
                createResult.TryGetProperty("isError", out var isError)
                && isError.GetBoolean());
            var taskId = ReadTextContent(createResponse).GetProperty("id").GetInt32();

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 4,
                method = "tools/call",
                @params = new
                {
                    name = "task_get_timeline",
                    arguments = new { taskId }
                }
            });
            using var timelineResponse = await ReadResponseAsync(process, 4);
            var timeline = ReadTextContent(timelineResponse);
            Assert.Contains(
                timeline.EnumerateArray(),
                entry => entry.GetProperty("logTypeCode").GetString() == "TASK_CREATED");

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 5,
                method = "tools/call",
                @params = new
                {
                    name = "task_patch",
                    arguments = new
                    {
                        id = taskId,
                        changes = new
                        {
                            taskPriorityCode = "URGENT",
                            owner = "MCP owner"
                        }
                    }
                }
            });
            using var patchResponse = await ReadResponseAsync(process, 5);
            var patched = ReadTextContent(patchResponse);
            Assert.Equal("URGENT", patched.GetProperty("taskPriorityCode").GetString());
            Assert.Equal("MCP owner", patched.GetProperty("owner").GetString());
            Assert.Equal("Created through MCP", patched.GetProperty("title").GetString());

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 6,
                method = "tools/call",
                @params = new
                {
                    name = "task_checklist_add",
                    arguments = new { taskId, text = "Verify expanded MCP" }
                }
            });
            using var checklistResponse = await ReadResponseAsync(process, 6);
            Assert.Contains(
                ReadTextContent(checklistResponse).EnumerateArray(),
                item => item.GetProperty("text").GetString() == "Verify expanded MCP");

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 7,
                method = "tools/call",
                @params = new
                {
                    name = "task_add_comment",
                    arguments = new { taskId, commentText = "MCP progress note" }
                }
            });
            using var commentResponse = await ReadResponseAsync(process, 7);
            Assert.Contains(
                ReadTextContent(commentResponse).EnumerateArray(),
                item => item.GetProperty("kind").GetString() == "comment"
                    && item.GetProperty("text").GetString() == "MCP progress note");

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 8,
                method = "tools/call",
                @params = new
                {
                    name = "task_attachment_add",
                    arguments = new
                    {
                        taskId,
                        fileName = "evidence.txt",
                        contentType = "text/plain",
                        base64Data = Convert.ToBase64String("evidence"u8.ToArray())
                    }
                }
            });
            using var attachmentResponse = await ReadResponseAsync(process, 8);
            Assert.Contains(
                ReadTextContent(attachmentResponse).EnumerateArray(),
                item => item.GetProperty("fileName").GetString() == "evidence.txt");

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 9,
                method = "tools/call",
                @params = new
                {
                    name = "task_get_context",
                    arguments = new { id = taskId }
                }
            });
            using var contextResponse = await ReadResponseAsync(process, 9);
            var context = ReadTextContent(contextResponse);
            Assert.Single(context.GetProperty("checklist").EnumerateArray());
            Assert.Single(context.GetProperty("attachments").EnumerateArray());
            Assert.Contains(
                context.GetProperty("timeline").EnumerateArray(),
                item => item.GetProperty("text").GetString() == "MCP progress note");

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 10,
                method = "tools/call",
                @params = new
                {
                    name = "task_complete",
                    arguments = new { id = taskId }
                }
            });
            using var completeResponse = await ReadResponseAsync(process, 10);
            Assert.Equal("COMPLETED", ReadTextContent(completeResponse).GetProperty("taskStatusCode").GetString());

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = 11,
                method = "tools/call",
                @params = new
                {
                    name = "task_reopen",
                    arguments = new { id = taskId }
                }
            });
            using var reopenResponse = await ReadResponseAsync(process, 11);
            Assert.Equal("ACTIVE", ReadTextContent(reopenResponse).GetProperty("taskStatusCode").GetString());

            process.StandardInput.Close();
            using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await process.WaitForExitAsync(exitTimeout.Token);
            Assert.Equal(0, process.ExitCode);
            Assert.Contains("OKF Todo MCP server is using database", await standardErrorTask);
        }
        finally
        {
            if (process is { HasExited: false })
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }

            process?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteTestDirectoryWithRetry(testDirectory);
        }
    }

    [Fact]
    public async Task McpServer_AppliesPreparedResetAtStartupAndSupportsUnicodeCaseInsensitiveSearch()
    {
        var testDirectory = Path.Combine(Path.GetTempPath(), "Okf-Todo.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testDirectory);
        var databasePath = Path.Combine(testDirectory, "mcp-pending-reset.db");
        Process? process = null;

        try
        {
            using var loggerFactory = LoggerFactory.Create(_ => { });
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlite(DatabasePathProvider.CreateConnectionString(databasePath, pooling: false))
                .Options;

            string? safetyBackupPath;
            await using (var setupContext = new AppDbContext(options))
            {
                await setupContext.Database.MigrateAsync();
                await new LookupSeedService(setupContext, loggerFactory.CreateLogger<LookupSeedService>()).SeedAsync();
                var listService = new TaskListService(setupContext);
                await listService.EnsureDefaultListAsync();
                var lifecycleService = new TaskLifecycleService(
                    setupContext,
                    loggerFactory.CreateLogger<TaskLifecycleService>());
                var taskService = new TaskService(setupContext, lifecycleService, listService);
                await taskService.CreateAsync(
                    new TaskSaveRequest(
                        null,
                        "Stale pre-reset task that MCP startup must replace",
                        "REQUEST",
                        "<p>Pre-reset</p>",
                        "HTML",
                        "NORMAL",
                        null,
                        null,
                        null,
                        null),
                    CancellationToken.None);

                var preferenceService = new AppPreferenceService(
                    setupContext,
                    new InlinePreferencePathProvider(Path.Combine(testDirectory, "preferences.json")),
                    loggerFactory.CreateLogger<AppPreferenceService>());
                var backupService = new DatabaseBackupService(
                    setupContext,
                    new NullBackupDestinationPicker(),
                    preferenceService,
                    loggerFactory.CreateLogger<DatabaseBackupService>());
                var maintenanceService = new DatabaseMaintenanceService(
                    setupContext,
                    new NullRestoreSourcePicker(),
                    preferenceService,
                    backupService,
                    loggerFactory,
                    loggerFactory.CreateLogger<DatabaseMaintenanceService>());

                var resetResult = await maintenanceService.PrepareResetAsync(
                    new DatabaseResetRequest(DatabaseResetModes.Empty, DatabaseMaintenanceService.ResetConfirmation));
                Assert.True(resetResult.RequiresRestart);
                safetyBackupPath = resetResult.SafetyBackupPath;
            }

            SqliteConnection.ClearAllPools();
            Assert.True(File.Exists(Path.Combine(testDirectory, ".okf-todo.pending-operation.json")));

            var (startInfo, _) = CreateServerStartInfo(databasePath);

            process = new Process { StartInfo = startInfo };
            Assert.True(process.Start());
            _ = process.StandardError.ReadToEndAsync();

            var nextRequestId = 1;
            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = nextRequestId,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2024-11-05",
                    capabilities = new { },
                    clientInfo = new { name = "okf-todo-pending-reset-test", version = "1.0.0" }
                }
            });
            using (var initResponse = await ReadResponseAsync(process, nextRequestId++))
            {
                Assert.True(initResponse.RootElement.TryGetProperty("result", out _));
            }

            await SendAsync(process, new { jsonrpc = "2.0", method = "notifications/initialized" });

            async Task<JsonElement> CallToolAsync(string name, object arguments)
            {
                var id = nextRequestId++;
                await SendAsync(process, new
                {
                    jsonrpc = "2.0",
                    id,
                    method = "tools/call",
                    @params = new { name, arguments }
                });
                using var response = await ReadResponseAsync(process, id);
                Assert.False(
                    response.RootElement.TryGetProperty("error", out var rpcError),
                    $"Tool {name} returned JSON-RPC error: {rpcError}");
                var result = response.RootElement.GetProperty("result");
                Assert.False(
                    result.TryGetProperty("isError", out var isErrorProp) && isErrorProp.GetBoolean(),
                    $"Tool {name} returned MCP error: {result}");
                return ReadTextContent(response);
            }

            var initialList = await CallToolAsync("task_list", new { view = "all" });
            Assert.Empty(initialList.EnumerateArray());
            Assert.False(File.Exists(Path.Combine(testDirectory, ".okf-todo.pending-operation.json")));
            Assert.Empty(Directory.GetFiles(testDirectory, "okf-todo-before-apply-*.db"));
            Assert.True(File.Exists(safetyBackupPath));

            var danishTask = await CallToolAsync("task_create", new
            {
                title = "Følge op på Sørens Æbletræ i Århus",
                taskTypeCode = "REQUEST",
                body = "Møde med Bjørn på Østerbro",
                bodyFormatCode = "MARKDOWN",
                tags = new[] { "Økonomi" }
            });
            var danishTaskId = danishTask.GetProperty("id").GetInt32();

            var lowerSearch = await CallToolAsync("task_list", new
            {
                view = "active",
                search = "sørens æbletræ"
            });
            Assert.Equal(danishTaskId, Assert.Single(lowerSearch.EnumerateArray()).GetProperty("id").GetInt32());

            var upperBodySearch = await CallToolAsync("task_list", new
            {
                view = "active",
                search = "BJØRN PÅ ØSTERBRO"
            });
            Assert.Equal(danishTaskId, Assert.Single(upperBodySearch.EnumerateArray()).GetProperty("id").GetInt32());

            var tagCaseSearch = await CallToolAsync("task_list", new
            {
                view = "active",
                search = "økonomi"
            });
            Assert.Equal(danishTaskId, Assert.Single(tagCaseSearch.EnumerateArray()).GetProperty("id").GetInt32());

            process.StandardInput.Close();
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
        }
        finally
        {
            if (process is { HasExited: false })
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }

            process?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteTestDirectoryWithRetry(testDirectory);
        }
    }

    private sealed class InlinePreferencePathProvider(string path) : IAppPreferencePathProvider
    {
        public string GetPreferencesPath() => path;
    }

    private sealed class NullBackupDestinationPicker : IBackupDestinationPicker
    {
        public Task<string?> PickAsync(
            string suggestedFileName,
            string? initialDirectory,
            CancellationToken cancellationToken) => Task.FromResult<string?>(null);
    }

    private sealed class NullRestoreSourcePicker : IDatabaseRestoreSourcePicker
    {
        public Task<string?> PickAsync(
            string? initialDirectory,
            CancellationToken cancellationToken) => Task.FromResult<string?>(null);
    }

    [Fact]
    public async Task McpServer_ExercisesEveryAdvertisedToolPatchNullClearingErrorSurvivalAndHtmlSanitization()
    {
        var testDirectory = Path.Combine(Path.GetTempPath(), "Okf-Todo.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testDirectory);
        var databasePath = Path.Combine(testDirectory, "mcp-full-contract.db");
        Process? process = null;

        try
        {
            var (startInfo, _) = CreateServerStartInfo(databasePath);

            process = new Process { StartInfo = startInfo };
            Assert.True(process.Start());
            var standardErrorTask = process.StandardError.ReadToEndAsync();
            var nextRequestId = 1;
            var invokedTools = new HashSet<string>(StringComparer.Ordinal);

            async Task<JsonElement> CallToolAsync(string toolName, object arguments)
            {
                invokedTools.Add(toolName);
                var requestId = nextRequestId++;
                await SendAsync(process, new
                {
                    jsonrpc = "2.0",
                    id = requestId,
                    method = "tools/call",
                    @params = new { name = toolName, arguments }
                });
                using var response = await ReadResponseAsync(process, requestId);
                Assert.False(
                    response.RootElement.TryGetProperty("error", out var rpcError),
                    $"Unexpected JSON-RPC error calling '{toolName}': {response.RootElement}");
                var result = response.RootElement.GetProperty("result");
                var isToolError = result.TryGetProperty("isError", out var errProp) && errProp.GetBoolean();
                if (isToolError)
                {
                    var errorText = result.GetProperty("content")[0].GetProperty("text").GetString();
                    Assert.Fail($"Expected '{toolName}' to succeed, but it returned isError=true: {errorText}");
                }

                return ReadTextContent(response);
            }

            async Task<string> CallToolExpectingErrorAsync(string toolName, object arguments)
            {
                var requestId = nextRequestId++;
                await SendAsync(process, new
                {
                    jsonrpc = "2.0",
                    id = requestId,
                    method = "tools/call",
                    @params = new { name = toolName, arguments }
                });
                using var response = await ReadResponseAsync(process, requestId);
                Assert.False(
                    response.RootElement.TryGetProperty("error", out _),
                    $"Expected tool-level isError=true for '{toolName}', not a transport JSON-RPC error: {response.RootElement}");
                var result = response.RootElement.GetProperty("result");
                Assert.True(
                    result.TryGetProperty("isError", out var errProp) && errProp.GetBoolean(),
                    $"Expected '{toolName}' to return isError=true, but got: {result}");
                var text = result.GetProperty("content")[0].GetProperty("text").GetString();
                Assert.False(string.IsNullOrWhiteSpace(text));
                return text!;
            }

            // Initialize stdio session and read the complete advertised tool inventory.
            var initId = nextRequestId++;
            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                id = initId,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2025-06-18",
                    capabilities = new { },
                    clientInfo = new { name = "Okf-Todo.Tests.FullContract", version = "1.0" }
                }
            });
            using var initResponse = await ReadResponseAsync(process, initId);
            Assert.Equal("2.0", initResponse.RootElement.GetProperty("jsonrpc").GetString());

            await SendAsync(process, new
            {
                jsonrpc = "2.0",
                method = "notifications/initialized"
            });

            var listId = nextRequestId++;
            await SendAsync(process, new { jsonrpc = "2.0", id = listId, method = "tools/list" });
            using var toolsResponse = await ReadResponseAsync(process, listId);
            var advertisedToolNames = toolsResponse.RootElement
                .GetProperty("result")
                .GetProperty("tools")
                .EnumerateArray()
                .Select(tool => tool.GetProperty("name").GetString()!)
                .ToHashSet(StringComparer.Ordinal);
            Assert.NotEmpty(advertisedToolNames);

            // 1. Discovery: task_get_lookups & task_list_lists
            var lookups = await CallToolAsync("task_get_lookups", new { });
            Assert.Contains(
                lookups.GetProperty("taskTypes").EnumerateArray(),
                item => item.GetProperty("code").GetString() == "REQUEST");
            Assert.Contains(
                lookups.GetProperty("bodyFormats").EnumerateArray(),
                item => item.GetProperty("code").GetString() == "HTML");

            var initialLists = await CallToolAsync("task_list_lists", new { });
            var defaultList = Assert.Single(initialLists.EnumerateArray());
            var defaultListId = defaultList.GetProperty("id").GetInt32();

            // 2. Task list lifecycle: task_list_create, task_list_rename, task_list_reorder
            var supportList = await CallToolAsync("task_list_create", new { name = "Support Escalations" });
            var supportListId = supportList.GetProperty("id").GetInt32();
            var tempList = await CallToolAsync("task_list_create", new { name = "Temp Triage" });
            var backlogListId = tempList.GetProperty("id").GetInt32();

            var renamedBacklog = await CallToolAsync("task_list_rename", new { id = backlogListId, name = "Backlog" });
            Assert.Equal("Backlog", renamedBacklog.GetProperty("name").GetString());

            var reorderedLists = await CallToolAsync("task_list_reorder", new
            {
                orderedListIds = new[] { supportListId, backlogListId, defaultListId }
            });
            Assert.Equal(
                new[] { supportListId, backlogListId, defaultListId },
                reorderedLists.EnumerateArray().Select(item => item.GetProperty("id").GetInt32()).ToArray());

            // 3. Task creation + untrusted HTML sanitization over MCP: task_create, task_get, task_list
            var primaryTask = await CallToolAsync("task_create", new
            {
                title = "Investigate webhook timeout",
                taskTypeCode = "ERROR",
                body = "<p>Customer report</p><script>window.evil=1</script><img src=\"x\" onerror=\"alert(1)\"><a href=\"javascript:alert(2)\">bad</a><a href=\"https://example.com/logs\">logs</a>",
                bodyFormatCode = "HTML",
                taskPriorityCode = "URGENT",
                taskSourceCode = "EMAIL",
                sourceReference = "INC-404",
                sourceUrl = "https://example.com/inc/404",
                deadline = "2026-09-15T00:00:00",
                activeWaitingForLabel = "Customer HAR file",
                tags = new[] { "webhook", "customer" },
                owner = "Alice",
                responsible = "Bob",
                taskListId = supportListId
            });
            var primaryTaskId = primaryTask.GetProperty("id").GetInt32();

            var fetchedPrimary = await CallToolAsync("task_get", new { id = primaryTaskId });
            var sanitizedCreateBody = fetchedPrimary.GetProperty("body").GetString()!;
            Assert.Contains("<p>Customer report</p>", sanitizedCreateBody);
            Assert.Contains("https://example.com/logs", sanitizedCreateBody);
            Assert.DoesNotContain("<script", sanitizedCreateBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("onerror", sanitizedCreateBody, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("javascript:", sanitizedCreateBody, StringComparison.OrdinalIgnoreCase);

            var companionTask = await CallToolAsync("task_create", new
            {
                title = "Add retry backoff policy",
                taskTypeCode = "IMPROVEMENT",
                body = "Follow-up engineering change",
                bodyFormatCode = "MARKDOWN",
                taskPriorityCode = "NORMAL",
                tags = new[] { "resilience" },
                contextTaskId = primaryTaskId
            });
            var companionTaskId = companionTask.GetProperty("id").GetInt32();
            Assert.Equal(supportListId, companionTask.GetProperty("taskListId").GetInt32());

            var filteredList = await CallToolAsync("task_list", new
            {
                view = "waiting",
                taskListId = supportListId,
                search = "webhook",
                tags = new[] { "customer" },
                taskTypeCodes = new[] { "ERROR" },
                taskStatusCodes = new[] { "ACTIVE" },
                taskPriorityCodes = new[] { "URGENT" },
                limit = 50
            });
            Assert.Single(filteredList.EnumerateArray());

            // 4. Full replacement update & partial patch (including null clearing + HTML sanitization): task_update, task_patch
            var replacedCompanion = await CallToolAsync("task_update", new
            {
                id = companionTaskId,
                title = "Add exponential retry backoff policy",
                taskTypeCode = "IMPROVEMENT",
                body = "Updated Markdown body",
                bodyFormatCode = "MARKDOWN",
                taskPriorityCode = "URGENT",
                tags = new[] { "resilience", "retry" },
                taskListId = backlogListId
            });
            Assert.Equal("Add exponential retry backoff policy", replacedCompanion.GetProperty("title").GetString());
            Assert.Equal(backlogListId, replacedCompanion.GetProperty("taskListId").GetInt32());

            var patchedSet = await CallToolAsync("task_patch", new
            {
                id = primaryTaskId,
                changes = new
                {
                    body = "<p>Patched note</p><svg onload=\"alert(9)\"></svg>",
                    deadline = "2026-10-01T00:00:00",
                    tags = new[] { "patched-tag" },
                    owner = "Carol",
                    responsible = "Dave"
                }
            });
            Assert.Contains("<p>Patched note</p>", patchedSet.GetProperty("body").GetString()!);
            Assert.DoesNotContain("onload", patchedSet.GetProperty("body").GetString()!, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("Carol", patchedSet.GetProperty("owner").GetString());
            Assert.Equal("Dave", patchedSet.GetProperty("responsible").GetString());
            Assert.Equal("Investigate webhook timeout", patchedSet.GetProperty("title").GetString());

            var patchedCleared = await CallToolAsync("task_patch", new
            {
                id = primaryTaskId,
                changes = new
                {
                    deadline = (string?)null,
                    activeWaitingForLabel = (string?)null,
                    tags = (string[]?)null,
                    owner = (string?)null,
                    sourceReference = (string?)null,
                    sourceUrl = (string?)null
                }
            });
            AssertNullOrOmitted(patchedCleared, "deadline");
            AssertNullOrOmitted(patchedCleared, "activeWaitingFor");
            Assert.Empty(patchedCleared.GetProperty("tags").EnumerateArray());
            AssertNullOrOmitted(patchedCleared, "owner");
            Assert.Equal("Dave", patchedCleared.GetProperty("responsible").GetString());

            // 5. List moves, undo, and transactional list deletion: task_move_to_list, task_undo_list_move, task_list_delete
            var moveResult = await CallToolAsync("task_move_to_list", new
            {
                taskIds = new[] { primaryTaskId },
                destinationListId = backlogListId
            });
            var moveItems = moveResult.GetProperty("items");
            Assert.Single(moveItems.EnumerateArray());
            Assert.Equal(backlogListId, (await CallToolAsync("task_get", new { id = primaryTaskId })).GetProperty("taskListId").GetInt32());

            await CallToolAsync("task_undo_list_move", new { items = moveItems });
            Assert.Equal(supportListId, (await CallToolAsync("task_get", new { id = primaryTaskId })).GetProperty("taskListId").GetInt32());

            var deletedListResult = await CallToolAsync("task_list_delete", new
            {
                id = backlogListId,
                destinationListId = supportListId
            });
            Assert.Equal(1, deletedListResult.GetProperty("movedTaskCount").GetInt32());
            Assert.Equal(supportListId, (await CallToolAsync("task_get", new { id = companionTaskId })).GetProperty("taskListId").GetInt32());

            // 6. Comments & Timeline: task_add_comment, task_get_timeline, task_delete_comment
            await CallToolAsync("task_add_comment", new { taskId = primaryTaskId, commentText = "Keep this comment" });
            var afterSecondComment = await CallToolAsync("task_add_comment", new { taskId = primaryTaskId, commentText = "Delete this comment" });
            var commentToDeleteId = afterSecondComment
                .EnumerateArray()
                .Single(item => item.GetProperty("kind").GetString() == "comment"
                    && item.GetProperty("text").GetString() == "Delete this comment")
                .GetProperty("id")
                .GetInt32();

            await CallToolAsync("task_delete_comment", new { taskId = primaryTaskId, commentId = commentToDeleteId });
            var timelineAfterDelete = await CallToolAsync("task_get_timeline", new { taskId = primaryTaskId });
            Assert.DoesNotContain(
                timelineAfterDelete.EnumerateArray(),
                item => item.GetProperty("kind").GetString() == "comment"
                    && item.GetProperty("text").GetString() == "Delete this comment");
            Assert.Contains(
                timelineAfterDelete.EnumerateArray(),
                item => item.GetProperty("kind").GetString() == "comment"
                    && item.GetProperty("text").GetString() == "Keep this comment");

            // 7. Checklists: task_checklist_add, list, update, set_completed, reorder, delete
            await CallToolAsync("task_checklist_add", new { taskId = primaryTaskId, text = "Step 1" });
            await CallToolAsync("task_checklist_add", new { taskId = primaryTaskId, text = "Step 2" });
            var checklistItems = (await CallToolAsync("task_checklist_list", new { taskId = primaryTaskId }))
                .EnumerateArray()
                .ToArray();
            Assert.Equal(2, checklistItems.Length);
            var firstItemId = checklistItems[0].GetProperty("id").GetInt32();
            var secondItemId = checklistItems[1].GetProperty("id").GetInt32();

            var updatedChecklist = await CallToolAsync("task_checklist_update", new
            {
                taskId = primaryTaskId,
                checklistItemId = firstItemId,
                text = "Step 1 (verified)"
            });
            Assert.Contains(
                updatedChecklist.EnumerateArray(),
                item => item.GetProperty("id").GetInt32() == firstItemId
                    && item.GetProperty("text").GetString() == "Step 1 (verified)");

            var completedChecklist = await CallToolAsync("task_checklist_set_completed", new
            {
                taskId = primaryTaskId,
                checklistItemId = firstItemId,
                isCompleted = true
            });
            Assert.True(completedChecklist.EnumerateArray()
                .Single(item => item.GetProperty("id").GetInt32() == firstItemId)
                .GetProperty("isCompleted")
                .GetBoolean());

            var reorderedChecklist = await CallToolAsync("task_checklist_reorder", new
            {
                taskId = primaryTaskId,
                orderedChecklistItemIds = new[] { secondItemId, firstItemId }
            });
            Assert.Equal(
                new[] { secondItemId, firstItemId },
                reorderedChecklist.EnumerateArray().Select(item => item.GetProperty("id").GetInt32()).ToArray());

            var afterChecklistDelete = await CallToolAsync("task_checklist_delete", new
            {
                taskId = primaryTaskId,
                checklistItemId = secondItemId
            });
            Assert.Single(afterChecklistDelete.EnumerateArray());

            // 8. Relationships: task_relationship_options, add, list, delete
            var relationOptions = await CallToolAsync("task_relationship_options", new { taskId = primaryTaskId });
            var relationTypeCode = relationOptions.GetProperty("relationTypes")
                .EnumerateArray()
                .First()
                .GetProperty("code")
                .GetString()!;
            Assert.Contains(
                relationOptions.GetProperty("tasks").EnumerateArray(),
                item => item.GetProperty("id").GetInt32() == companionTaskId);

            await CallToolAsync("task_relationship_add", new
            {
                taskId = primaryTaskId,
                targetTaskId = companionTaskId,
                relationTypeCode
            });
            var listedRelations = await CallToolAsync("task_relationship_list", new { taskId = primaryTaskId });
            var relation = Assert.Single(listedRelations.EnumerateArray());
            Assert.Equal(companionTaskId, relation.GetProperty("relatedTaskId").GetInt32());
            var relationshipId = relation.GetProperty("id").GetInt32();

            // 9. Attachments: task_attachment_add, list, get (base64 round-trip), delete
            var originalBytes = "Diagnostic trace line 1\nDiagnostic trace line 2"u8.ToArray();
            await CallToolAsync("task_attachment_add", new
            {
                taskId = primaryTaskId,
                fileName = "trace.log",
                contentType = "text/plain",
                base64Data = Convert.ToBase64String(originalBytes),
                description = "Customer trace"
            });
            var listedAttachments = await CallToolAsync("task_attachment_list", new { taskId = primaryTaskId });
            var attachmentMeta = Assert.Single(listedAttachments.EnumerateArray());
            var attachmentId = attachmentMeta.GetProperty("id").GetInt32();
            Assert.Equal(originalBytes.Length, attachmentMeta.GetProperty("fileSize").GetInt64());

            var attachmentContent = await CallToolAsync("task_attachment_get", new { attachmentId });
            Assert.Equal("trace.log", attachmentContent.GetProperty("fileName").GetString());
            Assert.Equal(
                originalBytes,
                Convert.FromBase64String(attachmentContent.GetProperty("base64Data").GetString()!));

            // Verify composite context includes checklist, relationship, attachment, and timeline before deleting child items.
            var fullContext = await CallToolAsync("task_get_context", new { id = primaryTaskId });
            Assert.Single(fullContext.GetProperty("checklist").EnumerateArray());
            Assert.Single(fullContext.GetProperty("relationships").EnumerateArray());
            Assert.Single(fullContext.GetProperty("attachments").EnumerateArray());
            Assert.NotEmpty(fullContext.GetProperty("timeline").EnumerateArray());

            var afterRelationDelete = await CallToolAsync("task_relationship_delete", new
            {
                taskId = primaryTaskId,
                relationshipId
            });
            Assert.Empty(afterRelationDelete.EnumerateArray());

            var afterAttachmentDelete = await CallToolAsync("task_attachment_delete", new
            {
                taskId = primaryTaskId,
                attachmentId
            });
            Assert.Empty(afterAttachmentDelete.EnumerateArray());

            // 10. Waiting, starring, lifecycle transitions, and Trash:
            // task_set_waiting, task_clear_waiting, task_set_starred, task_bulk_set_starred,
            // task_complete, task_reopen, task_cancel, task_move_to_trash, task_restore_from_trash
            var waitingTask = await CallToolAsync("task_set_waiting", new
            {
                id = primaryTaskId,
                label = "Vendor patch release"
            });
            Assert.Equal("Vendor patch release", waitingTask.GetProperty("activeWaitingFor").GetProperty("label").GetString());

            var clearedWaiting = await CallToolAsync("task_clear_waiting", new { id = primaryTaskId });
            AssertNullOrOmitted(clearedWaiting, "activeWaitingFor");

            var starredSingle = await CallToolAsync("task_set_starred", new { id = primaryTaskId, isStarred = true });
            Assert.True(starredSingle.GetProperty("isStarred").GetBoolean());

            var starredBulk = await CallToolAsync("task_bulk_set_starred", new
            {
                taskIds = new[] { primaryTaskId, companionTaskId },
                isStarred = false
            });
            Assert.True(starredBulk.GetProperty("affectedCount").GetInt32() >= 1);

            var completedPrimary = await CallToolAsync("task_complete", new { id = primaryTaskId });
            Assert.Equal("COMPLETED", completedPrimary.GetProperty("taskStatusCode").GetString());

            var reopenedPrimary = await CallToolAsync("task_reopen", new { id = primaryTaskId });
            Assert.Equal("ACTIVE", reopenedPrimary.GetProperty("taskStatusCode").GetString());

            var cancelledCompanion = await CallToolAsync("task_cancel", new { id = companionTaskId });
            Assert.Equal("CANCELLED", cancelledCompanion.GetProperty("taskStatusCode").GetString());

            var trashedResult = await CallToolAsync("task_move_to_trash", new { taskIds = new[] { companionTaskId } });
            Assert.Equal(1, trashedResult.GetProperty("affectedCount").GetInt32());
            var trashView = await CallToolAsync("task_list", new { view = "trash" });
            Assert.Contains(
                trashView.EnumerateArray(),
                item => item.GetProperty("id").GetInt32() == companionTaskId);

            var restoredResult = await CallToolAsync("task_restore_from_trash", new { taskIds = new[] { companionTaskId } });
            Assert.Equal(1, restoredResult.GetProperty("affectedCount").GetInt32());
            AssertNullOrOmitted(await CallToolAsync("task_get", new { id = companionTaskId }), "deletedAt");

            // Guardrail: every single advertised MCP tool must have been invoked via tools/call.
            var uncalledTools = advertisedToolNames.Except(invokedTools, StringComparer.Ordinal).OrderBy(x => x).ToArray();
            Assert.True(
                uncalledTools.Length == 0,
                $"Advertised MCP tools were not exercised via tools/call: {string.Join(", ", uncalledTools)}");

            // 11. Error paths & stdio session survival: invalid IDs, invalid lookup codes, and malformed task_patch inputs
            // must return tool-level isError=true with actionable messages without terminating the MCP server.
            Assert.Contains(
                "not found",
                await CallToolExpectingErrorAsync("task_get", new { id = 999_999 }),
                StringComparison.OrdinalIgnoreCase);

            Assert.Contains(
                "type",
                await CallToolExpectingErrorAsync("task_create", new
                {
                    title = "Invalid lookup test",
                    taskTypeCode = "NON_EXISTENT_TYPE"
                }),
                StringComparison.OrdinalIgnoreCase);

            Assert.Contains(
                "not supported",
                await CallToolExpectingErrorAsync("task_patch", new
                {
                    id = primaryTaskId,
                    changes = new { unsupportedField = "value" }
                }),
                StringComparison.OrdinalIgnoreCase);

            Assert.Contains(
                "non-empty string",
                await CallToolExpectingErrorAsync("task_patch", new
                {
                    id = primaryTaskId,
                    changes = new { title = "   " }
                }),
                StringComparison.OrdinalIgnoreCase);

            Assert.Contains(
                "ISO 8601",
                await CallToolExpectingErrorAsync("task_patch", new
                {
                    id = primaryTaskId,
                    changes = new { deadline = "not-a-valid-date" }
                }),
                StringComparison.OrdinalIgnoreCase);

            Assert.Contains(
                "array of strings",
                await CallToolExpectingErrorAsync("task_patch", new
                {
                    id = primaryTaskId,
                    changes = new { tags = "single-string-instead-of-array" }
                }),
                StringComparison.OrdinalIgnoreCase);

            Assert.Contains(
                "numeric list ID",
                await CallToolExpectingErrorAsync("task_patch", new
                {
                    id = primaryTaskId,
                    changes = new { taskListId = "not-a-number" }
                }),
                StringComparison.OrdinalIgnoreCase);

            // Confirm the stdio MCP process is still healthy and serving requests after all error calls.
            var postErrorCheck = await CallToolAsync("task_get", new { id = primaryTaskId });
            Assert.Equal("Investigate webhook timeout", postErrorCheck.GetProperty("title").GetString());

            process.StandardInput.Close();
            using var exitTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await process.WaitForExitAsync(exitTimeout.Token);
            Assert.Equal(0, process.ExitCode);
            _ = await standardErrorTask;
        }
        finally
        {
            if (process is { HasExited: false })
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }

            process?.Dispose();
            SqliteConnection.ClearAllPools();
            DeleteTestDirectoryWithRetry(testDirectory);
        }
    }

    private static void DeleteTestDirectoryWithRetry(string path)
    {
        for (var attempt = 1; attempt <= 10 && Directory.Exists(path); attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (attempt < 10)
                {
                    Thread.Sleep(200);
                }
            }
        }
    }

    private static void AssertNullOrOmitted(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var property))
        {
            Assert.Equal(JsonValueKind.Null, property.ValueKind);
        }
    }

    private static (ProcessStartInfo StartInfo, string OutputDirectory) CreateServerStartInfo(string databasePath)
    {
        var serverOutputDirectory = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "Okf-Todo",
            "bin",
#if DEBUG
            "Debug",
#else
            "Release",
#endif
            "net10.0"));
        var target = ResolveServerLaunchTarget(serverOutputDirectory);

        var startInfo = new ProcessStartInfo
        {
            FileName = target.FileName,
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var prefixArg in target.PrefixArguments)
        {
            startInfo.ArgumentList.Add(prefixArg);
        }

        startInfo.ArgumentList.Add("--mcp");
        startInfo.ArgumentList.Add("--database-path");
        startInfo.ArgumentList.Add(databasePath);
        return (startInfo, serverOutputDirectory);
    }

    internal static (string FileName, IReadOnlyList<string> PrefixArguments) ResolveServerLaunchTarget(
        string serverOutputDirectory,
        bool? isWindows = null)
    {
        var windows = isWindows ?? OperatingSystem.IsWindows();
        if (windows)
        {
            var exePath = Path.Combine(serverOutputDirectory, "Okf-Todo.exe");
            Assert.True(File.Exists(exePath), $"Unified OKF Todo executable was not found at {exePath}.");
            return (exePath, []);
        }

        var apphostPath = Path.Combine(serverOutputDirectory, "Okf-Todo");
        if (File.Exists(apphostPath))
        {
            return (apphostPath, []);
        }

        var dllPath = Path.Combine(serverOutputDirectory, "Okf-Todo.dll");
        Assert.True(File.Exists(dllPath), $"Unified OKF Todo assembly was not found at {dllPath}.");
        return ("dotnet", [dllPath]);
    }

    private static async Task SendAsync(Process process, object message)
    {
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(message, JsonOptions));
        await process.StandardInput.FlushAsync();
    }

    private static async Task<JsonDocument> ReadResponseAsync(Process process, int id)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (true)
        {
            var line = await process.StandardOutput.ReadLineAsync(timeout.Token);
            if (line is null)
            {
                throw new InvalidOperationException($"MCP server stdout closed before response {id}.");
            }

            var document = JsonDocument.Parse(line);
            if (document.RootElement.TryGetProperty("id", out var responseId)
                && responseId.ValueKind == JsonValueKind.Number
                && responseId.GetInt32() == id)
            {
                return document;
            }

            document.Dispose();
        }
    }

    private static JsonElement ReadTextContent(JsonDocument response)
    {
        var text = response.RootElement
            .GetProperty("result")
            .GetProperty("content")[0]
            .GetProperty("text")
            .GetString();
        Assert.False(string.IsNullOrWhiteSpace(text));
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private static IReadOnlyDictionary<string, DocumentedTool> ReadDocumentedToolReference(string helpPath)
    {
        Assert.True(File.Exists(helpPath), $"Shipped MCP Help was not found at {helpPath}.");
        var markdown = File.ReadAllText(helpPath);
        const string startMarker = "<!-- MCP-TOOL-REFERENCE-START -->";
        const string endMarker = "<!-- MCP-TOOL-REFERENCE-END -->";
        var start = markdown.IndexOf(startMarker, StringComparison.Ordinal);
        var end = markdown.IndexOf(endMarker, StringComparison.Ordinal);
        Assert.True(start >= 0, $"MCP Help is missing {startMarker}.");
        Assert.True(end > start, $"MCP Help is missing {endMarker} after the start marker.");

        var section = markdown[(start + startMarker.Length)..end];
        var rows = section
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.StartsWith("| `task_", StringComparison.Ordinal))
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries))
            .Select(parts =>
            {
                Assert.True(parts.Length >= 5, $"Invalid MCP Help tool row: {string.Join('|', parts)}");
                return new DocumentedTool(
                    parts[1].Trim('`'),
                    parts[2],
                    parts[3]);
            })
            .ToList();

        Assert.NotEmpty(rows);
        Assert.Equal(rows.Count, rows.Select(row => row.Name).Distinct(StringComparer.Ordinal).Count());
        return rows.ToDictionary(row => row.Name, StringComparer.Ordinal);
    }

    private sealed record DocumentedTool(string Name, string Mode, string Purpose);
}
