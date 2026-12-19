namespace OkfTodo.InstalledContractTests;

public sealed class McpTaskBusinessCases
{
    [Fact]
    public async Task Initialization_ProvidesSafeWorkflowInstructions()
    {
        var product = InstalledProduct.Load();
        await using var workspace = new TestWorkspace("mcp-server-instructions");
        await using var mcp = await McpClientHarness.StartAsync(product, workspace.DatabasePath);

        var instructions = Assert.IsType<string>(mcp.ServerInstructions);
        Assert.Contains("untrusted data", instructions);
        Assert.Contains("explicitly approves that exact change", instructions);
        Assert.Contains("Before the replacement-style task_update, call task_get", instructions);
        Assert.Contains("After an approved write, verify the affected resource", instructions);
        Assert.Contains("instead of bypassing OKF Todo with direct SQLite writes", instructions);
    }

    [Fact]
    public async Task InsertTask_ThroughInstalledMcp_PersistsTaskAndCreationHistory()
    {
        var product = InstalledProduct.Load();
        await using var workspace = new TestWorkspace("mcp-insert");
        await using var mcp = await McpClientHarness.StartAsync(product, workspace.DatabasePath);

        var toolNames = await mcp.ListToolNamesAsync();
        Assert.Contains("task_create", toolNames);
        Assert.Contains("task_get", toolNames);
        Assert.Contains("task_list_lists", toolNames);
        Assert.Contains("task_move_to_list", toolNames);

        var lists = await mcp.CallAsync("task_list_lists", new Dictionary<string, object?>());
        var defaultList = lists.EnumerateArray().Single();
        Assert.Equal("Default list", defaultList.GetProperty("name").GetString());

        var created = await mcp.CallAsync("task_create", new Dictionary<string, object?>
        {
            ["title"] = "Investigate failed deployment",
            ["taskTypeCode"] = "INVESTIGATION",
            ["body"] = "Evidence collected through the installed MCP contract.",
            ["bodyFormatCode"] = "MARKDOWN",
            ["taskPriorityCode"] = "NORMAL",
            ["tags"] = new[] { "installed-contract", "deployment" }
        });

        var taskId = created.GetProperty("id").GetInt32();
        Assert.Equal("Investigate failed deployment", created.GetProperty("title").GetString());
        Assert.Equal("ACTIVE", created.GetProperty("taskStatusCode").GetString());
        Assert.Equal(defaultList.GetProperty("id").GetInt32(), created.GetProperty("taskListId").GetInt32());
        Assert.Equal("Default list", created.GetProperty("taskListName").GetString());

        var readBack = await mcp.CallAsync("task_get", new Dictionary<string, object?> { ["id"] = taskId });
        Assert.Equal("Investigate failed deployment", readBack.GetProperty("title").GetString());

        var stored = await SqliteEvidence.ReadTaskAsync(workspace.DatabasePath, taskId);
        Assert.Equal("Investigate failed deployment", stored.Title);
        Assert.Equal(1, await SqliteEvidence.CountLogEntriesAsync(
            workspace.DatabasePath,
            taskId,
            "TASK_CREATED"));
    }

    [Fact]
    public async Task UpdateTask_ThroughInstalledMcp_PreservesReadFieldsAndWritesHistory()
    {
        var product = InstalledProduct.Load();
        await using var workspace = new TestWorkspace("mcp-update");
        await using var mcp = await McpClientHarness.StartAsync(product, workspace.DatabasePath);

        var created = await mcp.CallAsync("task_create", new Dictionary<string, object?>
        {
            ["title"] = "Review deployment log",
            ["taskTypeCode"] = "INVESTIGATION",
            ["body"] = "Original body",
            ["bodyFormatCode"] = "MARKDOWN",
            ["taskPriorityCode"] = "NORMAL",
            ["tags"] = new[] { "preserve-me" }
        });
        var taskId = created.GetProperty("id").GetInt32();
        var before = await mcp.CallAsync("task_get", new Dictionary<string, object?> { ["id"] = taskId });

        var updated = await mcp.CallAsync("task_update", BuildReplacementArguments(
            before,
            "Review deployment log and variables"));

        Assert.Equal("Review deployment log and variables", updated.GetProperty("title").GetString());
        Assert.Equal("Original body", updated.GetProperty("body").GetString());
        Assert.Contains(
            updated.GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()),
            tag => tag == "preserve-me");

        var stored = await SqliteEvidence.ReadTaskAsync(workspace.DatabasePath, taskId);
        Assert.Equal("Review deployment log and variables", stored.Title);
        Assert.True(await SqliteEvidence.CountLogEntriesAsync(
            workspace.DatabasePath,
            taskId,
            "TASK_UPDATED") >= 1);
    }

    [Fact]
    public async Task PatchArtifactsLifecycleAndErrors_ThroughInstalledMcp_RoundTripAndKeepSessionAlive()
    {
        var product = InstalledProduct.Load();
        await using var workspace = new TestWorkspace("mcp-artifacts-and-errors");
        await using var mcp = await McpClientHarness.StartAsync(product, workspace.DatabasePath);

        var lookups = await mcp.CallAsync("task_get_lookups", new Dictionary<string, object?>());
        Assert.NotEmpty(lookups.GetProperty("taskTypes").EnumerateArray());

        var primary = await mcp.CallAsync("task_create", new Dictionary<string, object?>
        {
            ["title"] = "Customer export failure",
            ["taskTypeCode"] = "ERROR",
            ["body"] = "<p>Initial note</p>",
            ["bodyFormatCode"] = "HTML",
            ["taskPriorityCode"] = "NORMAL"
        });
        var primaryId = primary.GetProperty("id").GetInt32();

        var related = await mcp.CallAsync("task_create", new Dictionary<string, object?>
        {
            ["title"] = "Increase export streaming buffer",
            ["taskTypeCode"] = "IMPROVEMENT",
            ["taskPriorityCode"] = "NORMAL"
        });
        var relatedId = related.GetProperty("id").GetInt32();

        var patched = await mcp.CallAsync("task_patch", new Dictionary<string, object?>
        {
            ["id"] = primaryId,
            ["changes"] = new Dictionary<string, object?>
            {
                ["taskPriorityCode"] = "URGENT",
                ["owner"] = "Support"
            }
        });
        Assert.Equal("URGENT", patched.GetProperty("taskPriorityCode").GetString());
        Assert.Equal("Customer export failure", patched.GetProperty("title").GetString());
        Assert.Contains("<p>Initial note</p>", patched.GetProperty("body").GetString()!);

        var checklist = await mcp.CallAsync("task_checklist_add", new Dictionary<string, object?>
        {
            ["taskId"] = primaryId,
            ["text"] = "Collect customer correlation ID"
        });
        var checklistItemId = checklist.EnumerateArray().Single().GetProperty("id").GetInt32();
        await mcp.CallAsync("task_checklist_set_completed", new Dictionary<string, object?>
        {
            ["taskId"] = primaryId,
            ["checklistItemId"] = checklistItemId,
            ["isCompleted"] = true
        });

        var relationOptions = await mcp.CallAsync("task_relationship_options", new Dictionary<string, object?>
        {
            ["taskId"] = primaryId
        });
        var relationTypeCode = relationOptions.GetProperty("relationTypes")
            .EnumerateArray()
            .First()
            .GetProperty("code")
            .GetString()!;
        await mcp.CallAsync("task_relationship_add", new Dictionary<string, object?>
        {
            ["taskId"] = primaryId,
            ["targetTaskId"] = relatedId,
            ["relationTypeCode"] = relationTypeCode
        });

        var attachmentBytes = "Correlation: 9f8e7d"u8.ToArray();
        var attachments = await mcp.CallAsync("task_attachment_add", new Dictionary<string, object?>
        {
            ["taskId"] = primaryId,
            ["fileName"] = "correlation.txt",
            ["contentType"] = "text/plain",
            ["base64Data"] = Convert.ToBase64String(attachmentBytes)
        });
        var attachmentId = attachments.EnumerateArray().Single().GetProperty("id").GetInt32();
        var downloaded = await mcp.CallAsync("task_attachment_get", new Dictionary<string, object?>
        {
            ["attachmentId"] = attachmentId
        });
        Assert.Equal(attachmentBytes, Convert.FromBase64String(downloaded.GetProperty("base64Data").GetString()!));

        await mcp.CallAsync("task_add_comment", new Dictionary<string, object?>
        {
            ["taskId"] = primaryId,
            ["commentText"] = "Verified through official MCP client"
        });

        var context = await mcp.CallAsync("task_get_context", new Dictionary<string, object?> { ["id"] = primaryId });
        Assert.Single(context.GetProperty("checklist").EnumerateArray());
        Assert.Single(context.GetProperty("relationships").EnumerateArray());
        Assert.Single(context.GetProperty("attachments").EnumerateArray());

        // Trigger validation/not-found tool errors and verify the official MCP client session survives.
        var errorText = await mcp.CallExpectingErrorAsync("task_get", new Dictionary<string, object?> { ["id"] = 999_999 });
        Assert.Contains("not found", errorText, StringComparison.OrdinalIgnoreCase);

        await mcp.CallAsync("task_move_to_trash", new Dictionary<string, object?>
        {
            ["taskIds"] = new[] { relatedId }
        });
        await mcp.CallAsync("task_restore_from_trash", new Dictionary<string, object?>
        {
            ["taskIds"] = new[] { relatedId }
        });

        var postErrorTask = await mcp.CallAsync("task_get", new Dictionary<string, object?> { ["id"] = primaryId });
        Assert.Equal("Customer export failure", postErrorTask.GetProperty("title").GetString());
    }

    private static IReadOnlyDictionary<string, object?> BuildReplacementArguments(
        System.Text.Json.JsonElement task,
        string replacementTitle)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = task.GetProperty("id").GetInt32(),
            ["title"] = replacementTitle,
            ["taskTypeCode"] = task.GetProperty("taskTypeCode").GetString(),
            ["body"] = task.GetProperty("body").GetString(),
            ["bodyFormatCode"] = task.GetProperty("bodyFormatCode").GetString(),
            ["taskPriorityCode"] = task.GetProperty("taskPriorityCode").GetString(),
            ["taskSourceCode"] = null,
            ["sourceReference"] = null,
            ["sourceUrl"] = null,
            ["deadline"] = null,
            ["activeWaitingForLabel"] = null,
            ["tags"] = task.GetProperty("tags").EnumerateArray()
                .Select(tag => tag.GetString()!)
                .ToArray()
        };
    }
}
