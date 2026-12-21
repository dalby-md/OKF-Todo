using System.Text.Json;

namespace OkfTodo.InstalledContractTests;

public sealed class Adr0003CrossLayerAndParityCases
{
    [Fact]
    public void InstalledOkfBundle_EntryPointAndAllReachableInternalLinksResolveInsideOkfRoot()
    {
        var product = InstalledProduct.Load();
        var knowledge = product.LoadOkfKnowledge();

        var report = knowledge.CrawlInternalLinksFromEntryPoint();

        Assert.Contains("index.md", report.VisitedRelativePaths);
        Assert.Contains("databases/okf-todo.md", report.VisitedRelativePaths);
        Assert.Contains("tables/index.md", report.VisitedRelativePaths);
        Assert.Contains("references/index.md", report.VisitedRelativePaths);
        Assert.Contains("references/application-command-interface.md", report.VisitedRelativePaths);
        Assert.Contains("references/integrity-rules.md", report.VisitedRelativePaths);
        Assert.Contains("references/relationships.md", report.VisitedRelativePaths);
        Assert.Contains("references/schema-lifecycle.md", report.VisitedRelativePaths);
        Assert.True(report.VerifiedLinkCount >= 25, $"Expected >= 25 internal OKF links, got {report.VerifiedLinkCount}.");

        var installedMarkdownFiles = Directory
            .GetFiles(knowledge.RootPath, "*.md", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(knowledge.RootPath, path).Replace('\\', '/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Equal(installedMarkdownFiles, report.VisitedRelativePaths);
    }

    [Fact]
    public async Task CrossPathParity_McpAndOkfCommandPreserveFieldsRejectInvalidInputReportMissingTasksAndPersistAcrossRestarts()
    {
        var product = InstalledProduct.Load();
        var knowledge = product.LoadOkfKnowledge();
        knowledge.RequireApplicationCommandContract("task.create", "task.get", "task.update");

        await using var mcpWorkspace = new TestWorkspace("adr0003-parity-mcp");
        await using var okfWorkspace = new TestWorkspace("adr0003-parity-okf");
        var okfClient = new OkfCommandClient(product, okfWorkspace.DatabasePath);

        int mcpTaskId;
        await using (var mcp = await McpClientHarness.StartAsync(product, mcpWorkspace.DatabasePath))
        {
            var mcpCreated = await mcp.CallAsync("task_create", new Dictionary<string, object?>
            {
                ["title"] = "Verify customer TLS certificate rotation",
                ["taskTypeCode"] = "REQUEST",
                ["body"] = "## Steps\n\n- Check intermediate chain",
                ["bodyFormatCode"] = "MARKDOWN",
                ["taskPriorityCode"] = "URGENT",
                ["taskSourceCode"] = "EMAIL",
                ["sourceReference"] = "INC-2026-441",
                ["sourceUrl"] = "https://example.com/incidents/441",
                ["activeWaitingForLabel"] = "Security operations team",
                ["owner"] = "Platform Support",
                ["responsible"] = "Alex",
                ["tags"] = new[] { "tls", "customer" }
            });
            mcpTaskId = mcpCreated.GetProperty("id").GetInt32();

            var okfCreated = await okfClient.ExecuteAsync("task.create", new
            {
                title = "Verify customer TLS certificate rotation",
                taskTypeCode = "REQUEST",
                body = "## Steps\n\n- Check intermediate chain",
                bodyFormatCode = "MARKDOWN",
                taskPriorityCode = "URGENT",
                taskSourceCode = "EMAIL",
                sourceReference = "INC-2026-441",
                sourceUrl = "https://example.com/incidents/441",
                deadline = (DateTime?)null,
                activeWaitingForLabel = "Security operations team",
                owner = "Platform Support",
                responsible = "Alex",
                tags = new[] { "tls", "customer" }
            });
            var okfTaskId = okfCreated.GetProperty("id").GetInt32();

            AssertEquivalentTaskState(mcpCreated, okfCreated);

            // Update only the title on both surfaces and verify every unrelated field is preserved.
            var mcpUpdated = await mcp.CallAsync("task_patch", new Dictionary<string, object?>
            {
                ["id"] = mcpTaskId,
                ["changes"] = new Dictionary<string, object?>
                {
                    ["title"] = "Verify reviewed customer TLS certificate rotation"
                }
            });

            var okfBeforeUpdate = await okfClient.ExecuteAsync("task.get", new { id = okfTaskId });
            var okfUpdated = await okfClient.ExecuteAsync("task.update", new
            {
                id = okfTaskId,
                title = "Verify reviewed customer TLS certificate rotation",
                taskTypeCode = ReadNullableString(okfBeforeUpdate, "taskTypeCode"),
                body = ReadNullableString(okfBeforeUpdate, "body"),
                bodyFormatCode = ReadNullableString(okfBeforeUpdate, "bodyFormatCode"),
                taskPriorityCode = ReadNullableString(okfBeforeUpdate, "taskPriorityCode"),
                taskSourceCode = ReadNullableString(okfBeforeUpdate, "taskSourceCode"),
                sourceReference = ReadNullableString(okfBeforeUpdate, "sourceReference"),
                sourceUrl = ReadNullableString(okfBeforeUpdate, "sourceUrl"),
                deadline = (DateTime?)null,
                activeWaitingForLabel = ReadActiveWaitingLabel(okfBeforeUpdate),
                owner = ReadNullableString(okfBeforeUpdate, "owner"),
                responsible = ReadNullableString(okfBeforeUpdate, "responsible"),
                tags = okfBeforeUpdate.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()).ToArray()
            });

            AssertEquivalentTaskState(mcpUpdated, okfUpdated);
            Assert.Equal("## Steps\n\n- Check intermediate chain", mcpUpdated.GetProperty("body").GetString());
            Assert.Equal("Security operations team", ReadActiveWaitingLabel(mcpUpdated));
            Assert.Equal("Platform Support", mcpUpdated.GetProperty("owner").GetString());
            Assert.Equal("Alex", mcpUpdated.GetProperty("responsible").GetString());

            // Invalid input rejection: blank title and unknown lookup code must fail on both surfaces.
            var mcpBlankTitleError = await mcp.CallExpectingErrorAsync("task_create", new Dictionary<string, object?>
            {
                ["title"] = "   ",
                ["taskTypeCode"] = "REQUEST"
            });
            var okfBlankTitleError = await okfClient.ExecuteExpectingFailureAsync("task.create", new
            {
                title = "   ",
                taskTypeCode = "REQUEST"
            });
            Assert.False(string.IsNullOrWhiteSpace(mcpBlankTitleError));
            Assert.False(string.IsNullOrWhiteSpace(okfBlankTitleError.Message));

            var mcpBadLookupError = await mcp.CallExpectingErrorAsync("task_create", new Dictionary<string, object?>
            {
                ["title"] = "Task with invalid type",
                ["taskTypeCode"] = "UNKNOWN_TASK_TYPE"
            });
            var okfBadLookupError = await okfClient.ExecuteExpectingFailureAsync("task.create", new
            {
                title = "Task with invalid type",
                taskTypeCode = "UNKNOWN_TASK_TYPE"
            });
            Assert.Contains("UNKNOWN_TASK_TYPE", mcpBadLookupError, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("UNKNOWN_TASK_TYPE", okfBadLookupError.Message, StringComparison.OrdinalIgnoreCase);

            // Missing task error reporting: non-existent task IDs fail cleanly without terminating the MCP session.
            var mcpMissingTaskError = await mcp.CallExpectingErrorAsync("task_get", new Dictionary<string, object?>
            {
                ["id"] = 999_999
            });
            var okfMissingTaskError = await okfClient.ExecuteExpectingFailureAsync("task.get", new
            {
                id = 999_999
            });
            Assert.False(string.IsNullOrWhiteSpace(mcpMissingTaskError));
            Assert.False(string.IsNullOrWhiteSpace(okfMissingTaskError.Message));

            // Confirm the existing task and session remain healthy after validation and not-found errors.
            var stillHealthy = await mcp.CallAsync("task_get", new Dictionary<string, object?>
            {
                ["id"] = mcpTaskId
            });
            Assert.Equal("Verify reviewed customer TLS certificate rotation", stillHealthy.GetProperty("title").GetString());
        }

        // Restart persistence + cross-mode interoperability on the same database:
        // After the first MCP server exits, append a comment through --okf-command, then open a brand-new MCP process.
        var sharedOkfClient = new OkfCommandClient(product, mcpWorkspace.DatabasePath);
        await sharedOkfClient.ExecuteAsync("task.comment.create", new
        {
            taskId = mcpTaskId,
            commentText = "Confirmed persisted state across process restart."
        });

        await using (var restartedMcp = await McpClientHarness.StartAsync(product, mcpWorkspace.DatabasePath))
        {
            var context = await restartedMcp.CallAsync("task_get_context", new Dictionary<string, object?>
            {
                ["id"] = mcpTaskId
            });
            var task = context.GetProperty("task");
            Assert.Equal("Verify reviewed customer TLS certificate rotation", task.GetProperty("title").GetString());
            Assert.Equal("URGENT", task.GetProperty("taskPriorityCode").GetString());
            Assert.Equal("Security operations team", ReadActiveWaitingLabel(task));

            var timelineEntries = context.GetProperty("timeline").EnumerateArray().ToArray();
            Assert.Contains(
                timelineEntries,
                entry => entry.TryGetProperty("text", out var text) &&
                         string.Equals(text.GetString(), "Confirmed persisted state across process restart.", StringComparison.Ordinal));
        }

        Assert.Equal(1, await SqliteEvidence.CountLogEntriesAsync(mcpWorkspace.DatabasePath, mcpTaskId, "TASK_CREATED"));
        Assert.Equal(1, await SqliteEvidence.CountLogEntriesAsync(okfWorkspace.DatabasePath, 1, "TASK_CREATED"));
        Assert.True(await SqliteEvidence.CountLogEntriesAsync(mcpWorkspace.DatabasePath, mcpTaskId, "TASK_UPDATED") >= 1);
        Assert.True(await SqliteEvidence.CountLogEntriesAsync(okfWorkspace.DatabasePath, 1, "TASK_UPDATED") >= 1);
    }

    [Fact]
    public async Task CrossLayerSchemaContract_InstalledOkfTableDocsMatchSqliteSchemasCreatedByMcpAndOkfCommand()
    {
        var product = InstalledProduct.Load();
        var knowledge = product.LoadOkfKnowledge();
        var documentedTables = knowledge.LoadDocumentedTables();
        Assert.True(documentedTables.Count >= 19, $"Expected at least 19 documented tables, found {documentedTables.Count}.");

        await using var mcpWorkspace = new TestWorkspace("adr0003-schema-mcp");
        await using (var mcp = await McpClientHarness.StartAsync(product, mcpWorkspace.DatabasePath))
        {
            await mcp.CallAsync("task_get_lookups", new Dictionary<string, object?>());
        }

        await using var okfWorkspace = new TestWorkspace("adr0003-schema-okf");
        var okfClient = new OkfCommandClient(product, okfWorkspace.DatabasePath);
        await okfClient.ExecuteAsync("task.lookups.get", new { });

        var mcpLiveSchema = await SqliteEvidence.InspectLiveSchemaAsync(mcpWorkspace.DatabasePath);
        var okfLiveSchema = await SqliteEvidence.InspectLiveSchemaAsync(okfWorkspace.DatabasePath);

        AssertSchemasMatch("MCP-initialized SQLite database", documentedTables, mcpLiveSchema);
        AssertSchemasMatch("OKF-command-initialized SQLite database", documentedTables, okfLiveSchema);
    }

    private static void AssertSchemasMatch(
        string surfaceLabel,
        IReadOnlyDictionary<string, OkfDocumentedTable> documented,
        IReadOnlyDictionary<string, OkfDocumentedTable> live)
    {
        Assert.Equal(
            documented.Keys.OrderBy(name => name, StringComparer.Ordinal),
            live.Keys.OrderBy(name => name, StringComparer.Ordinal));

        foreach (var (tableName, docTable) in documented.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var liveTable = live[tableName];

            var docColumns = docTable.Columns
                .OrderBy(column => column.Name, StringComparer.Ordinal)
                .ToArray();
            var liveColumns = liveTable.Columns
                .OrderBy(column => column.Name, StringComparer.Ordinal)
                .ToArray();
            Assert.True(
                docColumns.SequenceEqual(liveColumns),
                $"{surfaceLabel}: column mismatch on table '{tableName}'. " +
                $"OKF=[{string.Join(", ", docColumns)}] vs Live=[{string.Join(", ", liveColumns)}]");

            var docForeignKeys = docTable.ForeignKeys
                .OrderBy(fk => fk.FromColumn, StringComparer.Ordinal)
                .ThenBy(fk => fk.TargetTable, StringComparer.Ordinal)
                .ToArray();
            var liveForeignKeys = liveTable.ForeignKeys
                .OrderBy(fk => fk.FromColumn, StringComparer.Ordinal)
                .ThenBy(fk => fk.TargetTable, StringComparer.Ordinal)
                .ToArray();
            Assert.True(
                docForeignKeys.SequenceEqual(liveForeignKeys),
                $"{surfaceLabel}: foreign-key mismatch on table '{tableName}'. " +
                $"OKF=[{string.Join(", ", docForeignKeys)}] vs Live=[{string.Join(", ", liveForeignKeys)}]");

            var docIndexes = docTable.Indexes
                .OrderBy(index => index.Name, StringComparer.Ordinal)
                .ToArray();
            var liveIndexes = liveTable.Indexes
                .OrderBy(index => index.Name, StringComparer.Ordinal)
                .ToArray();
            Assert.Equal(docIndexes.Length, liveIndexes.Length);
            for (var i = 0; i < docIndexes.Length; i++)
            {
                Assert.Equal(docIndexes[i].Name, liveIndexes[i].Name);
                Assert.Equal(docIndexes[i].IsUnique, liveIndexes[i].IsUnique);
                Assert.Equal(docIndexes[i].IsPartial, liveIndexes[i].IsPartial);
                Assert.Equal(docIndexes[i].Columns, liveIndexes[i].Columns);
            }
        }
    }

    private static void AssertEquivalentTaskState(JsonElement mcpTask, JsonElement okfTask)
    {
        string[] scalarProperties =
        [
            "title",
            "taskTypeCode",
            "taskStatusCode",
            "body",
            "bodyFormatCode",
            "taskPriorityCode",
            "taskSourceCode",
            "sourceReference",
            "sourceUrl",
            "owner",
            "responsible",
            "taskListName"
        ];

        foreach (var property in scalarProperties)
        {
            Assert.Equal(
                ReadNullableString(mcpTask, property),
                ReadNullableString(okfTask, property));
        }

        Assert.Equal(ReadActiveWaitingLabel(mcpTask), ReadActiveWaitingLabel(okfTask));
        Assert.Equal(
            mcpTask.GetProperty("isStarred").GetBoolean(),
            okfTask.GetProperty("isStarred").GetBoolean());
        Assert.Equal(
            mcpTask.GetProperty("tags").EnumerateArray().Select(item => item.GetString()).OrderBy(tag => tag, StringComparer.Ordinal),
            okfTask.GetProperty("tags").EnumerateArray().Select(item => item.GetString()).OrderBy(tag => tag, StringComparer.Ordinal));
    }

    private static string? ReadActiveWaitingLabel(JsonElement task) =>
        task.TryGetProperty("activeWaitingFor", out var waitingFor) && waitingFor.ValueKind == JsonValueKind.Object
            ? ReadNullableString(waitingFor, "label")
            : null;

    private static string? ReadNullableString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property) && property.ValueKind != JsonValueKind.Null
            ? property.GetString()
            : null;
}
