using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    // Delay one real bridge response after the service has handled it. Other requests can finish normally.
    private static Task HoldNextReplyAsync(IPage page, string type) =>
        page.EvaluateAsync("""
            type => {
              delete window.releaseReply
              // sendBridgeMessageNow arms its deadline immediately before the synchronous
              // postMessage -> fetch call. Only pair a timer from that same turn with the request.
              const schedule = window.setTimeout
              let deadline
              window.setTimeout = (fn, delay, ...args) => {
                const id = schedule.call(window, fn, delay, ...args)
                deadline = delay === 15000 ? id : undefined
                queueMicrotask(() => { deadline = undefined })
                return id
              }
              const send = window.fetch
              window.fetch = async (...args) => {
                if (args[0] !== '/__ui-test/bridge' || JSON.parse(args[1].body).type !== type)
                  return send(...args)
                window.fetch = send
                window.setTimeout = schedule
                const held = deadline
                if (held === undefined) throw new Error('Missing bridge deadline for ' + type)
                const cancel = window.clearTimeout
                cancel.call(window, held)
                // Only an accepted response clears this exact timer in the app.
                window.heldReplyAccepted = false
                window.clearTimeout = id => {
                  if (id === held) {
                    window.heldReplyAccepted = true
                    window.clearTimeout = cancel
                  }
                  cancel.call(window, id)
                }
                const response = await send(...args)
                await new Promise(resolve => { window.releaseReply = resolve })
                return response
              }
            }
            """, type);

    private static Task WaitForHeldReplyAsync(IPage page) =>
        page.WaitForFunctionAsync("() => typeof window.releaseReply === 'function'");

    private static async Task ReleaseReplyAsync(IPage page)
    {
        await page.EvaluateAsync("() => window.releaseReply()");
        await WaitForAppIdleAsync(page);
    }

    private static async Task ReleaseBridgeReplyAsync(IPage page)
    {
        Assert.Null(await page.Locator("body").GetAttributeAsync("data-app-idle"));
        await ReleaseReplyAsync(page);
        Assert.True(await page.EvaluateAsync<bool>("window.heldReplyAccepted"),
            "The app did not consume the held bridge reply.");
    }

    [Fact]
    public async Task WorkspaceRace_DarkStylesheetCanArriveAfterTheAppIsIdle()
    {
        await RunWorkspaceTestAsync("dark-stylesheet", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Dark stylesheet");
            var requested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await page.RouteAsync("**/css/dark-theme.css*", async route =>
            {
                requested.TrySetResult();
                await release.Task.WaitAsync(TimeSpan.FromSeconds(30));
                await route.ContinueAsync();
            }, new() { Times = 1 });

            await OpenAppearancePreferencesAsync(page);
            await page.Locator("[data-preference-select='color-scheme'] [data-value='DARK']").ClickAsync();
            try
            {
                await requested.Task.WaitAsync(TimeSpan.FromSeconds(15));
                await WaitForAppIdleAsync(page);
                var styled = WaitForDarkThemeAsync(page);
                Assert.False(await page.EvaluateAsync<bool>("!!document.querySelector('#dark-theme-stylesheet').sheet"));
                Assert.False(styled.IsCompleted);
                release.TrySetResult();
                await styled;
            }
            finally
            {
                release.TrySetResult();
            }
            Assert.Equal("rgb(17, 25, 34)", await page.Locator("#waiting-text")
                .EvaluateAsync<string>("el => getComputedStyle(el).backgroundColor"));
        });
    }

    [Fact]
    public async Task WorkspaceRace_ConcurrentFixturesKeepSeparateBoundOrigins()
    {
        await using var first = await UiAppFixture.CreateAsync();
        await using var second = await UiAppFixture.CreateAsync();
        Assert.NotEqual(new Uri(first.BaseUrl).Port, new Uri(second.BaseUrl).Port);
        await first.SeedTaskAsync("First server only");
        Assert.Contains("task.create", first.BridgeMessageTypes);
        Assert.DoesNotContain("task.create", second.BridgeMessageTypes);
    }

    [Fact]
    public async Task WorkspaceRace_InvalidCreateReportsInlineValidation()
    {
        await RunWorkspaceTestAsync("create-invalid", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateTaskThroughDialogAsync(page, "   "));
            Assert.Contains("Title is required.", error.Message);
            Assert.Equal("new-task-title-input", await page.EvaluateAsync<string>("document.activeElement.id"));
        });
    }

    private static Task RejectBridgeRequestAsync(IPage page, string type) =>
        page.EvaluateAsync("""
            type => {
              const send = window.chrome.webview.postMessage
              window.chrome.webview.postMessage = message => {
                if (JSON.parse(message).type === type)
                  throw new Error('Test bridge rejected ' + type)
                send(message)
              }
            }
            """, type);

    [Theory]
    [InlineData("lookup.settings.update")]
    [InlineData("lookup.settings.colors.reset")]
    public async Task WorkspaceRace_LookupFailuresReportTheRejectedOperation(string operation)
    {
        await RunWorkspaceTestAsync("lookup-failure", seedSampleTasks: true, test: async (page, _) =>
        {
            await page.Locator("#settings-button").ClickAsync();
            await page.Locator("[data-preference-section='data-values']").ClickAsync();
            await WaitForAppIdleAsync(page);
            await RejectBridgeRequestAsync(page, operation);
            InvalidOperationException error;
            if (operation == "lookup.settings.update")
            {
                await page.Locator("[data-lookup-group='taskTypes']").ClickAsync();
                await page.Locator(".lookup-list-edit-button[data-code='CRITICAL_ERROR']").ClickAsync();
                await page.Locator("#lookup-edit-name").FillAsync("Rejected edit");
                error = await Assert.ThrowsAsync<InvalidOperationException>(() => SaveLookupAsync(page));
            }
            else
            {
                await page.Locator("#lookup-reset-all-colors-button").ClickAsync();
                await page.Locator("#confirmation-confirm-button").ClickAsync();
                error = await Assert.ThrowsAsync<InvalidOperationException>(() => AssertColorsResetAsync(page));
            }
            Assert.Contains($"Test bridge rejected {operation}", error.Message);
        });
    }

    [Fact]
    public async Task WorkspaceRace_DismissingSelectionTipStaysBusyUntilSaved()
    {
        await RunWorkspaceTestAsync("selection-tip", seedSampleTasks: true, test: async (page, _) =>
        {
            await HoldNextReplyAsync(page, "layout.preference.save");
            await page.Locator("#task-selection-coachmark-dismiss").ClickAsync();
            await WaitForHeldReplyAsync(page);
            Assert.True(await page.Locator("#task-selection-coachmark").IsHiddenAsync());
            Assert.Null(await page.Locator("body").GetAttributeAsync("data-app-idle"));
            await ReleaseBridgeReplyAsync(page);
            await page.ReloadAsync();
            await WaitForAppStartedAsync(page);
            Assert.True(await page.Locator("#task-selection-coachmark").IsHiddenAsync());
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkspaceRace_RejectedCreateReportsTheBridgeError(bool useShortcut)
    {
        await RunWorkspaceTestAsync("create-rejected", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await RejectBridgeRequestAsync(page, "task.create");
            var error = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                if (useShortcut)
                {
                    await page.Keyboard.PressAsync("F2");
                    await page.Locator("#new-task-title-input").FillAsync("Rejected task");
                    await page.Keyboard.PressAsync("F8");
                    await AssertTaskCreatedAsync(page);
                }
                else
                {
                    await CreateTaskThroughDialogAsync(page, "Rejected task");
                }
            });
            Assert.Contains("Test bridge rejected task.create", error.Message);
            Assert.True(await page.Locator("#new-task-save-button").IsEnabledAsync());
        });
    }

    [Theory]
    [InlineData("task.export.markdown", "#task-export-confirm-button")]
    [InlineData("task.export.html", "#task-export-copy-html-button")]
    public async Task WorkspaceRace_RejectedExportReportsTheBridgeError(string type, string button)
    {
        await RunAuditCheckAsync(async (page, _) =>
        {
            await page.Locator("#task-export-button").ClickAsync();
            await RejectBridgeRequestAsync(page, type);
            await page.Locator(button).ClickAsync();
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => AssertExportCompletedAsync(page));
            Assert.Contains($"Test bridge rejected {type}", error.Message);
            Assert.True(await page.Locator(button).IsEnabledAsync());
        });
    }

    [Fact]
    public async Task WorkspaceRace_ExportWaitsForClipboardAfterBridgeIsIdle()
    {
        await RunAuditCheckAsync(async (page, _) =>
        {
            await page.EvaluateAsync("""
                () => {
                  navigator.clipboard.write = async () => {
                    await new Promise(resolve => { window.releaseReply = resolve })
                    throw new Error('Test clipboard rejected HTML')
                  }
                }
                """);
            await page.Locator("#task-export-button").ClickAsync();
            await page.Locator("#task-export-copy-html-button").ClickAsync();
            await WaitForHeldReplyAsync(page);
            await WaitForAppIdleAsync(page);
            var completion = AssertExportCompletedAsync(page);
            Assert.True(await page.Locator("#task-export-cancel-button").IsDisabledAsync());
            await ReleaseReplyAsync(page);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => completion);
            Assert.Contains("Test clipboard rejected HTML", error.Message);
        });
    }

    [Fact]
    public async Task WorkspaceRace_RejectedPreferenceReportsErrorAfterPreviousSuccess()
    {
        await RunWorkspaceTestAsync("preference-rejected", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await OpenAppearancePreferencesAsync(page);
            var choices = page.Locator("[data-preference-select='font-size']");
            await choices.Locator("[data-value='LARGE']").ClickAsync();
            await AssertStatusAsync(page, "Font size saved");
            await RejectBridgeRequestAsync(page, "layout.preference.save");
            await choices.Locator("[data-value='STANDARD']").ClickAsync();
            var error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => AssertStatusAsync(page, "Font size saved"));
            Assert.Contains("Test bridge rejected layout.preference.save", error.Message);
        });
    }

    [Fact]
    public async Task WorkspaceRace_StarStatusWaitsForReplyAndReportsRejectedRemoval()
    {
        await RunWorkspaceTestAsync("star-status", installClock: true, prepare: fixture => fixture.SeedTaskAsync("Star status"), test: async (page, _) =>
        {
            var star = page.Locator(".task-row-star-button");
            await HoldNextReplyAsync(page, "task.star.set");
            await star.ClickAsync();
            await WaitForHeldReplyAsync(page);
            await page.Clock.FastForwardAsync(16_000);
            var completion = AssertStatusAsync(page, "Task starred");
            await ReleaseBridgeReplyAsync(page);
            await completion;
            Assert.Equal("true", await star.GetAttributeAsync("aria-pressed"));

            await RejectBridgeRequestAsync(page, "task.star.set");
            await star.ClickAsync();
            var error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => AssertStatusAsync(page, "Star removed"));
            Assert.Contains("Test bridge rejected task.star.set", error.Message);
            Assert.Equal("true", await star.GetAttributeAsync("aria-pressed"));
        });
    }

    [Fact]
    public async Task WorkspaceRace_ArmingAHoldDoesNotSuppressAnUnrelatedTimeout()
    {
        await RunWorkspaceTestAsync("unheld-timeout", installClock: true,
            prepare: fixture => fixture.SeedTaskAsync("Timeout"), test: async (page, _) =>
        {
            await page.EvaluateAsync("""
                () => {
                  const send = window.fetch
                  window.fetch = (...args) => args[0] === '/__ui-test/bridge'
                    && JSON.parse(args[1].body).type === 'task.star.set'
                      ? new Promise(() => {})
                      : send(...args)
                }
                """);
            await HoldNextReplyAsync(page, "task.get");
            await page.Locator(".task-row-star-button").ClickAsync();
            await page.Clock.FastForwardAsync(16_000);
            await WaitForAppIdleAsync(page);
            Assert.Contains("Timed out waiting for task.star.set.", await page.Locator("#save-status").TextContentAsync());
        });
    }

    [Fact]
    public async Task WorkspaceRace_CreateWaitsForTheSavedTaskBeforeOpeningStarred()
    {
        await RunWorkspaceTestAsync("create-delayed", async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await HoldNextReplyAsync(page, "task.get");
            var creation = CreateTaskThroughDialogAsync(page, "Delayed task");
            await WaitForHeldReplyAsync(page);
            Assert.True(await page.Locator("#new-task-overlay").IsVisibleAsync());
            Assert.True(await page.Locator("#new-task-save-button").IsDisabledAsync());
            Assert.False(creation.IsCompleted);
            await ReleaseBridgeReplyAsync(page);
            await creation;
            var id = (await fixture.ReadTaskEvidenceAsync("Delayed task")).TaskId;
            await fixture.SendBridgeAsync("task.star.set", new { id, isStarred = true });
            await OpenTaskViewAsync(page, "starred", "Starred");
            Assert.Equal("Delayed task", await page.Locator("#task-title").InputValueAsync());
        });
    }

    [Fact]
    public async Task WorkspaceRace_ChangingEditorKeepsWorkspaceBusyDuringInitialization()
    {
        await RunWorkspaceTestAsync("editor-loading-race", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Original");
            await page.Locator("#settings-button").ClickAsync();
            await WaitForAppIdleAsync(page);
            await page.EvaluateAsync("""
                () => {
                  const initialize = window.Editor.initialize
                  window.Editor.initialize = async options => {
                    window.Editor.initialize = initialize
                    await new Promise(resolve => { window.releaseReply = resolve })
                    return initialize(options)
                  }
                }
                """);
            await page.Locator("[data-preference-select='editor-mode'] [data-value='MARKDOWN']").ClickAsync();
            await WaitForHeldReplyAsync(page);
            Assert.Null(await page.Locator("body").GetAttributeAsync("data-app-idle"));
            await ReleaseReplyAsync(page);
            Assert.Equal("markdown", await page.EvaluateAsync<string>("window.Editor.getMode()"));
            await page.Locator("#settings-close-button").ClickAsync();
            await CreateTaskThroughDialogAsync(page, "After switch");
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkspaceRace_EditorPreferenceReplyDoesNotChangeDirtyState(bool edit)
    {
        await RunWorkspaceTestAsync("editor-preference-race", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Original");
            await page.Locator("#settings-button").ClickAsync();
            await HoldNextReplyAsync(page, "editor.preference.save");
            await page.Locator("[data-preference-select='editor-mode'] [data-value='MARKDOWN']").ClickAsync();
            await WaitForHeldReplyAsync(page);
            await page.Locator("#settings-close-button").ClickAsync();
            if (edit)
            {
                await page.Locator("#task-title").FillAsync("Later edit");
                await ReleaseBridgeReplyAsync(page);
                Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());
                await page.Locator("#new-task-button").ClickAsync();
                Assert.True(await page.Locator("#unsaved-changes-overlay").IsVisibleAsync());
            }
            else
            {
                await page.Locator("#new-task-button").ClickAsync();
                Assert.True(await page.Locator("#new-task-overlay").IsVisibleAsync());
                await ReleaseBridgeReplyAsync(page);
                Assert.True(await page.Locator("#new-task-title-input").IsEditableAsync());
            }
        });
    }

    [Theory]
    [InlineData("task.update")]
    [InlineData("task.star.set")]
    public async Task WorkspaceRace_SaveAndStarKeepLaterEditsDirty(string action)
    {
        await RunWorkspaceTestAsync("save-race", async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Original");
            var title = page.Locator("#task-title");
            if (action == "task.update") await title.FillAsync("First save");
            await HoldNextReplyAsync(page, action);
            await page.Keyboard.PressAsync(action == "task.update" ? "F8" : "F4");
            await WaitForHeldReplyAsync(page);
            await title.FillAsync("Later edit");
            Assert.Equal("Later edit", await title.InputValueAsync());
            await ReleaseBridgeReplyAsync(page);
            var saved = await fixture.ReadTaskEvidenceAsync(action == "task.update" ? "First save" : "Original");
            Assert.Equal("Later edit", await title.InputValueAsync());
            Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());
            await page.Keyboard.PressAsync("F2");
            await page.Locator("#unsaved-cancel-button").ClickAsync();
            await page.Keyboard.PressAsync("F8");
            await WaitForAppIdleAsync(page);
            Assert.Equal(saved.TaskId, (await fixture.ReadTaskEvidenceAsync("Later edit")).TaskId);
        });
    }

    [Theory]
    [InlineData("task.update")]
    [InlineData("taskList.list")]
    public async Task WorkspaceRace_SaveKeepsBodyAndListEditsUntilNextSave(string message)
    {
        await RunWorkspaceTestAsync("save-body-race", prepare: CreateSupportListAsync, test: async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Original");
            await page.Locator("#task-title").FillAsync("First save");
            await HoldNextReplyAsync(page, message);
            await page.Keyboard.PressAsync("F8");
            await WaitForHeldReplyAsync(page);
            await page.Locator("#task-list-owner").SelectOptionAsync(new SelectOptionValue { Label = SupportListName });
            await FocusEditorAsync(page);
            await page.Keyboard.TypeAsync("Later body");
            await ReleaseBridgeReplyAsync(page);
            Assert.Equal(SupportListName, await page.Locator("#task-list-owner option:checked").TextContentAsync());
            Assert.Equal("Unsaved changes", await page.Locator("#save-status").TextContentAsync());
            Assert.DoesNotContain("Later body", await fixture.ReadTaskBodyAsync("First save"));
            await page.Keyboard.PressAsync("F8");
            await WaitForAppIdleAsync(page);
            await WaitForListScopeAndTaskAsync(page, SupportListName, "First save");
            Assert.Contains("Later body", await fixture.ReadTaskBodyAsync("First save"));
        });
    }

    [Fact]
    public async Task WorkspaceRace_EditingCancelsPendingRowSelection()
    {
        await RunWorkspaceTestAsync("selection-race", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "One");
            await CreateTaskThroughDialogAsync(page, "Two");
            await HoldNextReplyAsync(page, "task.get");
            await TaskRowShell(page, "One").Locator(".task-row").ClickAsync();
            await WaitForHeldReplyAsync(page);
            await page.Locator("#task-title").FillAsync("Later edit");
            await ReleaseBridgeReplyAsync(page);
            Assert.Equal("Later edit", await page.Locator("#task-title").InputValueAsync());
            Assert.Equal("Two", await page.Locator(".task-row.is-selected .task-row-title").InnerTextAsync());
            await TaskRowShell(page, "One").Locator(".task-row").ClickAsync();
            await page.Locator("#unsaved-discard-button").ClickAsync();
            await WaitForFocusedTaskAsync(page, "One");
        });
    }

    [Theory]
    [InlineData("task.attachment.list")]
    [InlineData("task.checklist.list")]
    [InlineData("task.timeline.get")]
    [InlineData("task.relation.options")]
    public async Task WorkspaceRace_OlderResponsesCannotReplaceOpenTaskDetails(string message)
    {
        await RunWorkspaceTestAsync("details-race", async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Alpha");
            await CreateTaskThroughDialogAsync(page, "Beta");
            await CreateTaskThroughDialogAsync(page, "Gamma");
            foreach (var name in new[] { "Alpha", "Beta" })
            {
                var id = (await fixture.ReadTaskEvidenceAsync(name)).TaskId;
                await fixture.SendBridgeAsync("task.checklist.create", new { taskId = id, text = "Item " + name });
                await fixture.SendBridgeAsync("task.comment.create", new { taskId = id, commentText = "Comment " + name });
                await fixture.SendBridgeAsync("task.attachment.create", new
                {
                    taskId = id, fileName = name + ".txt", contentType = "text/plain",
                    base64Data = "SGVsbG8=", description = (string?)null
                });
            }
            await HoldNextReplyAsync(page, message);
            await TaskRowShell(page, "Alpha").Locator(".task-row").ClickAsync();
            await WaitForHeldReplyAsync(page);
            await TaskRowShell(page, "Beta").Locator(".task-row").ClickAsync();
            await page.WaitForFunctionAsync("""
                () => document.querySelector('#timeline-list').innerText.includes('Comment Beta')
                   && document.querySelector('.checklist-text')?.value === 'Item Beta'
                """);
            await ReleaseBridgeReplyAsync(page);
            Assert.Equal("Beta", await page.Locator("#task-title").InputValueAsync());
            Assert.Equal("Item Beta", await page.Locator(".checklist-text").InputValueAsync());
            Assert.Contains("Comment Beta", await page.Locator("#timeline-list").InnerTextAsync());
            Assert.Equal("Beta.txt", await page.Locator(".attachment-name").InnerTextAsync());
            Assert.Contains("Alpha", await page.Locator("#relationship-task").TextContentAsync());
            Assert.DoesNotContain("Beta", await page.Locator("#relationship-task").TextContentAsync());
        });
    }

    [Theory]
    [InlineData("checklist")]
    [InlineData("attachment")]
    [InlineData("relation")]
    public async Task WorkspaceRace_LateDetailSaveCannotChangeAnotherTask(string section)
    {
        await RunWorkspaceTestAsync("other-task-save", async (page, fixture) =>
        {
            await PrepareDetailTasksAsync(page, section);
            await HoldNextReplyAsync(page, $"task.{section}.create");
            await AddDetailAsync(page, fixture, section);
            await WaitForHeldReplyAsync(page);

            await TaskRowShell(page, "Beta task").Locator(".task-row").ClickAsync();
            await page.WaitForFunctionAsync("""
                () => document.querySelector('#task-title').value === 'Beta task'
                  && !document.querySelector('#task-form').hasAttribute('aria-busy')
                  && document.querySelector('#save-status').textContent === 'Loaded'
                """);
            await page.Locator("#checklist-new-text").FillAsync("Beta draft");
            await ReleaseBridgeReplyAsync(page);

            Assert.Equal("Beta task", await page.Locator("#task-title").InputValueAsync());
            Assert.Equal("Beta draft", await page.Locator("#checklist-new-text").InputValueAsync());
            Assert.Equal(0, await page.Locator(".checklist-row, .attachment-name, .relationship-row").CountAsync());
            Assert.Equal("Add file", await page.Locator("#attachment-add-button").TextContentAsync());
            await AssertStatusAsync(page, "Loaded");

            await TaskRowShell(page, "Alpha task").Locator(".task-row").ClickAsync();
            await WaitForAppIdleAsync(page);
            Assert.Equal(1, await page.Locator(".checklist-row, .attachment-name, .relationship-row").CountAsync());
        });
    }

    [Theory]
    [InlineData("checklist")]
    [InlineData("attachment")]
    [InlineData("relation")]
    public async Task WorkspaceRace_OlderTimelineCannotHideANewerComment(string section)
    {
        await RunWorkspaceTestAsync("same-task-timeline", async (page, fixture) =>
        {
            await PrepareDetailTasksAsync(page, section);
            await HoldNextReplyAsync(page, "task.timeline.get");
            await AddDetailAsync(page, fixture, section);
            await WaitForHeldReplyAsync(page);
            await page.Locator("#comment-text").FillAsync("Newest note");
            await page.Locator("#comment-add-button").ClickAsync();
            var comment = page.Locator("#timeline-list").GetByText("Newest note");
            await comment.WaitForAsync();
            await page.WaitForFunctionAsync("() => document.querySelector('#save-status').textContent === 'Comment added'");
            await ReleaseBridgeReplyAsync(page);

            Assert.True(await comment.IsVisibleAsync());
            await AssertStatusAsync(page, "Comment added");
            Assert.Equal(1, (await fixture.ReadTaskEvidenceAsync("Alpha task")).CommentCount);
        });
    }

    private static async Task PrepareDetailTasksAsync(IPage page, string section)
    {
        await DismissFirstRunPromptAsync(page);
        if (section == "relation")
        {
            await CreateTaskThroughDialogAsync(page, "Related task");
            await OpenTaskDetailsPreferencesAsync(page);
            await page.Locator("#show-relationships").CheckAsync();
            await WaitForAppIdleAsync(page);
            await page.Locator("#settings-close-button").ClickAsync();
        }
        await CreateTaskThroughDialogAsync(page, "Beta task");
        await CreateTaskThroughDialogAsync(page, "Alpha task");
    }

    private static async Task AddDetailAsync(IPage page, UiAppFixture fixture, string section)
    {
        switch (section)
        {
            case "relation":
                var id = (await fixture.ReadTaskEvidenceAsync("Related task")).TaskId;
                await page.Locator("#relationship-task").SelectOptionAsync(id.ToString());
                await page.Locator("#relationship-add-button").ClickAsync();
                break;
            case "attachment":
                await page.Locator("#attachment-file").SetInputFilesAsync(new FilePayload
                {
                    Name = "Alpha.txt", MimeType = "text/plain", Buffer = [65]
                });
                break;
            case "checklist":
                await page.Locator("#checklist-new-text").FillAsync("Alpha item");
                await page.Locator("#checklist-add-button").ClickAsync();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(section));
        }
    }

    [Fact]
    public async Task WorkspaceRace_ReopeningSameTaskRejectsOldTimeline()
    {
        await RunWorkspaceTestAsync("reopen-race", async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Alpha");
            await CreateTaskThroughDialogAsync(page, "Beta");
            var id = (await fixture.ReadTaskEvidenceAsync("Alpha")).TaskId;
            await HoldNextReplyAsync(page, "task.timeline.get");
            await TaskRowShell(page, "Alpha").Locator(".task-row").ClickAsync();
            await WaitForHeldReplyAsync(page);
            await fixture.SendBridgeAsync("task.comment.create", new { taskId = id, commentText = "New entry" });
            await TaskRowShell(page, "Beta").Locator(".task-row").ClickAsync();
            await page.WaitForFunctionAsync("() => document.querySelector('#task-title').value === 'Beta'");
            await TaskRowShell(page, "Alpha").Locator(".task-row").ClickAsync();
            await page.Locator("#timeline-list").Filter(new() { HasText = "New entry" }).WaitForAsync();
            await ReleaseBridgeReplyAsync(page);
            Assert.Contains("New entry", await page.Locator("#timeline-list").InnerTextAsync());
        });
    }

    [Fact]
    public async Task WorkspaceRace_F3DuringTaskLoadKeepsSearchFocus()
    {
        await RunWorkspaceTestAsync("pending-focus-race", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Alpha");
            await CreateTaskThroughDialogAsync(page, "Beta");
            await HoldNextReplyAsync(page, "task.get");
            await TaskRowShell(page, "Alpha").Locator(".task-row").ClickAsync();
            await WaitForHeldReplyAsync(page);
            await page.Keyboard.PressAsync("F3");
            await ReleaseBridgeReplyAsync(page);
            Assert.Equal("task-search", await page.EvaluateAsync<string>("document.activeElement.id"));
        });
    }

    [Theory]
    [InlineData("row")]
    [InlineData("escape")]
    [InlineData("filter")]
    [InlineData("empty")]
    public async Task WorkspaceRace_F3KeepsFocusAfterEarlierKeyboardActions(string action)
    {
        await RunWorkspaceTestAsync("focus-race", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            if (action != "empty") await CreateTaskThroughDialogAsync(page, "Alpha");
            var focus = await page.EvaluateAsync<string>("""
                async action => {
                  const search = document.querySelector('#task-search')
                  const key = name => document.activeElement.dispatchEvent(new KeyboardEvent('keydown', {
                    key: name, bubbles: true, cancelable: true
                  }))
                  if (action === 'filter') document.querySelector('#task-filter-button').click()
                  else {
                    search.focus()
                    search.value = 'Alpha'
                    search.dispatchEvent(new Event('input',{bubbles:true}))
                    key(action === 'row' ? 'ArrowDown' : 'Escape')
                  }
                  await Promise.resolve()
                  key('F3')
                  if (document.activeElement !== search) throw Error('Search did not get focus')
                  await new Promise(done => requestAnimationFrame(() => setTimeout(done, 0)))
                  return document.activeElement.id || document.activeElement.className
                }
                """, action);
            Assert.Equal("task-search", focus);
        });
    }

    [Fact]
    public async Task WorkspaceRace_LateCommentReplyKeepsNewerChecklistHistory()
    {
        await RunWorkspaceTestAsync("late-comment", async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Original");
            await HoldNextReplyAsync(page, "task.comment.create");
            await page.Locator("#comment-text").FillAsync("First note");
            await page.Locator("#comment-add-button").ClickAsync();
            await WaitForHeldReplyAsync(page);
            await AddDetailAsync(page, fixture, "checklist");
            await page.WaitForFunctionAsync("() => document.querySelector('#save-status').textContent === 'Checklist item added'");
            Assert.True(await page.Locator("#comment-add-button").IsDisabledAsync());
            await ReleaseBridgeReplyAsync(page);

            var timeline = await page.Locator("#timeline-list").InnerTextAsync();
            Assert.Contains("First note", timeline);
            Assert.Contains("Checklist item added: Alpha item", timeline);
            Assert.Empty(await page.Locator("#comment-text").InputValueAsync());
            await AssertStatusAsync(page, "Checklist item added");
        });
    }

    [Fact]
    public async Task WorkspaceRace_LateChecklistReplyCannotReplaceNewerItemsOrDraft()
    {
        await RunWorkspaceTestAsync("late-checklist", async (page, fixture) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Original");
            await HoldNextReplyAsync(page, "task.checklist.create");
            await AddDetailAsync(page, fixture, "checklist");
            await WaitForHeldReplyAsync(page);
            var input = page.Locator("#checklist-new-text");
            await input.FillAsync("Next item");
            await input.PressAsync("Enter");
            await page.WaitForFunctionAsync("() => document.querySelectorAll('.checklist-row').length === 2");
            await input.FillAsync("Unsent draft");
            await ReleaseBridgeReplyAsync(page);

            Assert.Equal(2, await page.Locator(".checklist-row").CountAsync());
            Assert.Equal("Unsent draft", await input.InputValueAsync());
            Assert.Equal(2, (await fixture.ReadTaskEvidenceAsync("Original")).ChecklistItemCount);
        });
    }

    [Fact]
    public async Task WorkspaceRace_LateCommentDeletionCannotEraseAnotherTasksTimeline()
    {
        await RunWorkspaceTestAsync("late-delete", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            foreach (var title in new[] { "Beta", "Alpha" })
            {
                await CreateTaskThroughDialogAsync(page, title);
                await page.Locator("#comment-text").FillAsync(title + " note");
                await page.Locator("#comment-add-button").ClickAsync();
                await AssertStatusAsync(page, "Comment added");
            }
            await HoldNextReplyAsync(page, "task.comment.delete");
            await page.Locator(".timeline-delete-comment-button").ClickAsync();
            await page.Locator("#confirmation-confirm-button").ClickAsync();
            await WaitForHeldReplyAsync(page);
            await TaskRowShell(page, "Beta").Locator(".task-row").ClickAsync();
            var note = page.Locator("#timeline-list").GetByText("Beta note");
            await note.WaitForAsync();
            await ReleaseBridgeReplyAsync(page);
            Assert.True(await note.IsVisibleAsync());
            await AssertStatusAsync(page, "Loaded");
        });
    }

    [Fact]
    public async Task WorkspaceRace_PostingCommentPreservesNextDraft()
    {
        await RunWorkspaceTestAsync("comment-race", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Original");
            var comment = page.Locator("#comment-text");
            await comment.FillAsync("Sent comment");
            await HoldNextReplyAsync(page, "task.comment.create");
            await comment.PressAsync("Control+Enter");
            await WaitForHeldReplyAsync(page);
            await comment.FillAsync("Next comment");
            await ReleaseBridgeReplyAsync(page);
            Assert.Contains("Sent comment", await page.Locator("#timeline-list").InnerTextAsync());
            Assert.Equal("Next comment", await comment.InputValueAsync());
            await comment.PressAsync("Control+Enter");
            await WaitForAppIdleAsync(page);
            Assert.Empty(await comment.InputValueAsync());
            Assert.Contains("Next comment", await page.Locator("#timeline-list").InnerTextAsync());
        });
    }

    [Fact]
    public async Task WorkspaceRace_ReselectingOpenTaskCancelsPendingSelection()
    {
        await RunWorkspaceTestAsync("back-race", async (page, _) =>
        {
            await DismissFirstRunPromptAsync(page);
            await CreateTaskThroughDialogAsync(page, "Alpha");
            await CreateTaskThroughDialogAsync(page, "Beta");
            await HoldNextReplyAsync(page, "task.get");
            await TaskRowShell(page, "Alpha").Locator(".task-row").ClickAsync();
            await WaitForHeldReplyAsync(page);
            await TaskRowShell(page, "Beta").Locator(".task-row").ClickAsync();
            await ReleaseBridgeReplyAsync(page);
            Assert.Equal("Beta", await page.Locator("#task-title").InputValueAsync());
        });
    }
}
