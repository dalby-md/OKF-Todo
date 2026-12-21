using System.Text.RegularExpressions;

namespace OkfTodo.InstalledContractTests;

internal sealed class OkfKnowledge
{
    private static readonly Regex FencedCodeBlockRegex = new(
        @"```[\s\S]*?```",
        RegexOptions.Compiled);
    private static readonly Regex MarkdownLinkRegex = new(
        @"(?<!!)\[[^\]]+\]\(([^)]+)\)",
        RegexOptions.Compiled);
    private static readonly Regex HeadingRegex = new(
        @"^#{1,6}\s+(.+?)\s*$",
        RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex TableIndexEntryRegex = new(
        @"^\*\s+\[([A-Za-z0-9_]+)\]\(([A-Za-z0-9_-]+\.md)\)",
        RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex SchemaColumnRowRegex = new(
        @"^\|\s*`([^`]+)`\s*\|\s*`([^`]+)`\s*\|\s*(Yes|No)\s*\|\s*[^|]+\|\s*([^|]+?)\s*\|$",
        RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex PrimaryKeyRoleRegex = new(
        @"primary key position (\d+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex ForeignKeyBulletRegex = new(
        @"^-\s+`([^`]+)`\s+references\s+(?:\[([A-Za-z0-9_]+)\]\([^)]+\)|([A-Za-z0-9_]+))\.`([^`]+)`;\s+delete\s+`([^`]+)`,\s+update\s+`([^`]+)`\.\s*$",
        RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex IndexBulletRegex = new(
        @"^-\s+`([^`]+)`\s+on\s+(.+?):\s+(unique|non-unique)(?:,\s*(partial))?\.\s*$",
        RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex BacktickIdentifierRegex = new(
        @"`([^`]+)`",
        RegexOptions.Compiled);

    private readonly string rootPath;

    public OkfKnowledge(string rootPath)
    {
        this.rootPath = Path.GetFullPath(rootPath);
        RequireFile(Path.Combine(this.rootPath, "index.md"));
    }

    public string RootPath => rootPath;

    public string RequireApplicationCommandContract(params string[] requiredTerms)
    {
        var path = Path.Combine(rootPath, "references", "application-command-interface.md");
        var content = File.ReadAllText(RequireFile(path));
        RequireTerms(path, content, requiredTerms);
        return content;
    }

    public OkfTable RequireTable(string fileName, string tableName, params string[] requiredColumns)
    {
        var path = Path.Combine(rootPath, "tables", fileName);
        var content = File.ReadAllText(RequireFile(path));
        RequireTerms(path, content, [$"# {tableName}", .. requiredColumns.Select(column => $"`{column}`")]);
        return new OkfTable(tableName, requiredColumns.ToHashSet(StringComparer.Ordinal));
    }

    public OkfBundleCrawlReport CrawlInternalLinksFromEntryPoint()
    {
        var entryPath = RequireFile(Path.Combine(rootPath, "index.md"));
        var entryContent = File.ReadAllText(entryPath);
        RequireTerms(entryPath, entryContent, ["okf_version:", "title:", "# Todo Database"]);

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        queue.Enqueue(entryPath);

        var secondaryIndexes = new[]
        {
            Path.Combine(rootPath, "databases", "index.md"),
            Path.Combine(rootPath, "tables", "index.md"),
            Path.Combine(rootPath, "references", "index.md")
        };
        foreach (var indexCandidate in secondaryIndexes)
        {
            if (File.Exists(indexCandidate))
            {
                queue.Enqueue(RequireFile(indexCandidate));
            }
        }

        var verifiedLinks = 0;
        while (queue.Count > 0)
        {
            var currentFile = queue.Dequeue();
            var relativeCurrent = NormalizeRelativePath(Path.GetRelativePath(rootPath, currentFile));
            if (!visited.Add(relativeCurrent))
            {
                continue;
            }

            var rawContent = NormalizeLineEndings(File.ReadAllText(currentFile));
            var strippedContent = FencedCodeBlockRegex.Replace(rawContent, string.Empty);
            var currentDirectory = Path.GetDirectoryName(currentFile)
                ?? throw new InvalidDataException($"Could not resolve parent directory for '{currentFile}'.");

            foreach (Match match in MarkdownLinkRegex.Matches(strippedContent))
            {
                var target = match.Groups[1].Value.Trim();
                if (string.IsNullOrWhiteSpace(target) ||
                    target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                    target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (target.StartsWith('#'))
                {
                    RequireHeadingAnchor(currentFile, strippedContent, target[1..]);
                    verifiedLinks++;
                    continue;
                }

                var hashIndex = target.IndexOf('#', StringComparison.Ordinal);
                var pathPart = hashIndex >= 0 ? target[..hashIndex] : target;
                var anchorPart = hashIndex >= 0 ? target[(hashIndex + 1)..] : string.Empty;

                var resolvedTarget = RequireFile(Path.Combine(
                    currentDirectory,
                    pathPart.Replace('/', Path.DirectorySeparatorChar)));
                verifiedLinks++;

                if (!string.IsNullOrWhiteSpace(anchorPart))
                {
                    var targetContent = FencedCodeBlockRegex.Replace(
                        NormalizeLineEndings(File.ReadAllText(resolvedTarget)),
                        string.Empty);
                    RequireHeadingAnchor(resolvedTarget, targetContent, anchorPart);
                }

                if (resolvedTarget.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                {
                    queue.Enqueue(resolvedTarget);
                }
            }
        }

        return new OkfBundleCrawlReport(visited, verifiedLinks);
    }

    public IReadOnlyDictionary<string, OkfDocumentedTable> LoadDocumentedTables()
    {
        var tablesIndexPath = RequireFile(Path.Combine(rootPath, "tables", "index.md"));
        var tablesIndexContent = NormalizeLineEndings(File.ReadAllText(tablesIndexPath));
        var entries = TableIndexEntryRegex.Matches(tablesIndexContent);
        if (entries.Count == 0)
        {
            throw new InvalidDataException($"Installed OKF tables index '{tablesIndexPath}' listed no tables.");
        }

        var tables = new Dictionary<string, OkfDocumentedTable>(StringComparer.Ordinal);
        foreach (Match entry in entries)
        {
            var expectedName = entry.Groups[1].Value;
            var fileName = entry.Groups[2].Value;
            var tableDocPath = RequireFile(Path.Combine(rootPath, "tables", fileName));
            var doc = ParseTableDocument(tableDocPath, expectedName);
            tables.Add(doc.Name, doc);
        }

        return tables;
    }

    private static OkfDocumentedTable ParseTableDocument(string path, string expectedTableName)
    {
        var content = NormalizeLineEndings(File.ReadAllText(path));
        RequireTerms(path, content, [$"# {expectedTableName}", "## Schema", "## Relationships", "## Indexes"]);

        var schemaSection = ExtractSection(path, content, "## Schema");
        var relationshipsSection = ExtractSection(path, content, "## Relationships");
        var indexesSection = ExtractSection(path, content, "## Indexes");

        var columns = new List<OkfColumnSpec>();
        foreach (Match match in SchemaColumnRowRegex.Matches(schemaSection))
        {
            var name = match.Groups[1].Value;
            var sqliteType = match.Groups[2].Value;
            var isNotNull = string.Equals(match.Groups[3].Value, "No", StringComparison.OrdinalIgnoreCase);
            var roleText = match.Groups[4].Value;
            var pkMatch = PrimaryKeyRoleRegex.Match(roleText);
            var pkPosition = pkMatch.Success ? int.Parse(pkMatch.Groups[1].Value) : 0;
            columns.Add(new OkfColumnSpec(name, sqliteType, isNotNull, pkPosition));
        }

        if (columns.Count == 0)
        {
            throw new InvalidDataException($"Installed OKF table '{path}' defined no columns under ## Schema.");
        }

        var foreignKeys = new List<OkfForeignKeySpec>();
        if (!relationshipsSection.Contains("No foreign keys originate from this table.", StringComparison.Ordinal))
        {
            foreach (Match match in ForeignKeyBulletRegex.Matches(relationshipsSection))
            {
                var fromColumn = match.Groups[1].Value;
                var targetTable = !string.IsNullOrEmpty(match.Groups[2].Value)
                    ? match.Groups[2].Value
                    : match.Groups[3].Value;
                var targetColumn = match.Groups[4].Value;
                var onDelete = match.Groups[5].Value;
                var onUpdate = match.Groups[6].Value;
                foreignKeys.Add(new OkfForeignKeySpec(fromColumn, targetTable, targetColumn, onDelete, onUpdate));
            }
        }

        var indexes = new List<OkfIndexSpec>();
        if (!indexesSection.Contains("No secondary indexes are defined.", StringComparison.Ordinal))
        {
            foreach (Match match in IndexBulletRegex.Matches(indexesSection))
            {
                var indexName = match.Groups[1].Value;
                var indexColumns = BacktickIdentifierRegex.Matches(match.Groups[2].Value)
                    .Select(columnMatch => columnMatch.Groups[1].Value)
                    .ToArray();
                var isUnique = string.Equals(match.Groups[3].Value, "unique", StringComparison.OrdinalIgnoreCase);
                var isPartial = !string.IsNullOrEmpty(match.Groups[4].Value);
                indexes.Add(new OkfIndexSpec(indexName, indexColumns, isUnique, isPartial));
            }
        }

        return new OkfDocumentedTable(expectedTableName, columns, foreignKeys, indexes);
    }

    private static string ExtractSection(string path, string content, string heading)
    {
        var startIndex = content.IndexOf(heading, StringComparison.Ordinal);
        if (startIndex < 0)
        {
            throw new InvalidDataException($"Missing section '{heading}' in '{path}'.");
        }

        var afterHeading = startIndex + heading.Length;
        var nextSection = content.IndexOf("\n## ", afterHeading, StringComparison.Ordinal);
        return nextSection >= 0
            ? content[afterHeading..nextSection]
            : content[afterHeading..];
    }

    private static void RequireHeadingAnchor(string path, string content, string anchor)
    {
        var slugs = HeadingRegex.Matches(content)
            .Select(match => ToHeadingSlug(match.Groups[1].Value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!slugs.Contains(anchor))
        {
            throw new InvalidDataException(
                $"Installed OKF file '{path}' does not contain heading anchor '#{anchor}'.");
        }
    }

    private static string ToHeadingSlug(string headingText)
    {
        var cleaned = Regex.Replace(headingText.Trim().ToLowerInvariant(), @"[^\p{L}\p{N}\s-]", string.Empty);
        return Regex.Replace(cleaned, @"\s+", "-");
    }

    private static string NormalizeLineEndings(string content) =>
        content.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static string NormalizeRelativePath(string relativePath) =>
        relativePath.Replace('\\', '/');

    private static void RequireTerms(string path, string content, IEnumerable<string> requiredTerms)
    {
        foreach (var term in requiredTerms)
        {
            if (!content.Contains(term, StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"Installed OKF file '{path}' does not describe required contract term '{term}'.");
            }
        }
    }

    private string RequireFile(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var relativePath = Path.GetRelativePath(rootPath, fullPath);
        if (relativePath.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relativePath))
        {
            throw new InvalidDataException($"OKF link escaped the installed OKF root: '{path}'.");
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"Installed OKF file was not found: '{fullPath}'.", fullPath);
        }

        return fullPath;
    }
}

internal sealed record OkfTable(string Name, IReadOnlySet<string> Columns);

internal sealed record OkfBundleCrawlReport(
    IReadOnlySet<string> VisitedRelativePaths,
    int VerifiedLinkCount);

internal sealed record OkfColumnSpec(
    string Name,
    string SqliteType,
    bool IsNotNull,
    int PrimaryKeyPosition);

internal sealed record OkfForeignKeySpec(
    string FromColumn,
    string TargetTable,
    string TargetColumn,
    string OnDelete,
    string OnUpdate);

internal sealed record OkfIndexSpec(
    string Name,
    IReadOnlyList<string> Columns,
    bool IsUnique,
    bool IsPartial);

internal sealed record OkfDocumentedTable(
    string Name,
    IReadOnlyList<OkfColumnSpec> Columns,
    IReadOnlyList<OkfForeignKeySpec> ForeignKeys,
    IReadOnlyList<OkfIndexSpec> Indexes);
