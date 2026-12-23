using System.Globalization;
using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    // Keep both clocks just before a date boundary across every reload.
    private static readonly DateTime DeadlineTestTime = new(2026, 12, 31, 23, 59, 59, DateTimeKind.Unspecified);

    private static Okf_Todo.Tests.FixedTimeProvider DeadlineClock(string zoneId)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        return new Okf_Todo.Tests.FixedTimeProvider(TimeZoneInfo.ConvertTimeToUtc(DeadlineTestTime, zone), zone);
    }

    [Fact]
    public async Task UpcomingDeadlinePills_HighlightLocalHorizonInLightAndDarkThemesOnlyForActiveTasks()
    {
        await RunWorkspaceTestAsync(
            "upcoming-deadline-pills",
            clock: DeadlineClock("Pacific/Kiritimati"),
            width: 1500,
            height: 960,
            failOnConsoleErrors: true,
            test: async (page, fixture) =>
            {
                await DismissFirstRunPromptAsync(page);

                // The wire format always uses Gregorian dates, including under a Buddhist calendar.
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");
                var today = DeadlineTestTime.Date;
                const string overdueTitle = "Deadline overdue yesterday";
                const string dueTodayTitle = "Deadline due today";
                const string dueSoonTitle = "Deadline due in 13 days";
                const string boundaryTitle = "Deadline due in 14 days";
                const string farFutureTitle = "Deadline far future";

                await CreateTaskWithDeadlineAsync(fixture, overdueTitle, today.AddDays(-1));
                var dueTodayTaskId = await CreateTaskWithDeadlineAsync(fixture, dueTodayTitle, today);
                var dueSoonTaskId = await CreateTaskWithDeadlineAsync(fixture, dueSoonTitle, today.AddDays(13));
                await CreateTaskWithDeadlineAsync(fixture, boundaryTitle, today.AddDays(14));
                await CreateTaskWithDeadlineAsync(fixture, farFutureTitle, today.AddDays(450));

                await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
                await WaitForAppStartedAsync(page);
                await WaitForAppIdleAsync(page);

                // Light theme classes and computed colors (default N = 14).
                await AssertDeadlineBadgeClassesAsync(page, overdueTitle, hasOverdue: true, hasDueSoon: false);
                await AssertDeadlineBadgeClassesAsync(page, dueTodayTitle, hasOverdue: false, hasDueSoon: true);
                await AssertDeadlineBadgeClassesAsync(page, dueSoonTitle, hasOverdue: false, hasDueSoon: true);
                await AssertDeadlineBadgeClassesAsync(page, boundaryTitle, hasOverdue: false, hasDueSoon: false);
                await AssertDeadlineBadgeClassesAsync(page, farFutureTitle, hasOverdue: false, hasDueSoon: false);

                var lightOverdueStyle = await ReadDeadlineBadgeStyleAsync(page, overdueTitle);
                var lightDueSoonStyle = await ReadDeadlineBadgeStyleAsync(page, dueSoonTitle);
                var lightFutureStyle = await ReadDeadlineBadgeStyleAsync(page, farFutureTitle);

                Assert.Equal("rgb(180, 35, 24)", lightOverdueStyle.BackgroundColor);
                Assert.Equal("rgb(255, 255, 255)", lightOverdueStyle.Color);

                Assert.Equal("rgb(255, 255, 255)", lightDueSoonStyle.BackgroundColor);
                Assert.Equal("rgb(180, 35, 24)", lightDueSoonStyle.Color);
                Assert.Equal("rgb(217, 45, 32)", lightDueSoonStyle.BorderTopColor);
                Assert.Equal("1px", lightDueSoonStyle.BorderTopWidth);

                Assert.Equal("rgb(238, 241, 244)", lightFutureStyle.BackgroundColor);
                Assert.Equal("rgb(55, 65, 81)", lightFutureStyle.Color);
                Assert.InRange(Math.Abs(lightDueSoonStyle.Height - lightFutureStyle.Height), 0, 1.01);

                // Dark theme computed colors match Graphite Workbench defaults.
                await OpenAppearancePreferencesAsync(page);
                await page.Locator("[data-preference-select='color-scheme'] .preference-choice[data-value='DARK']").ClickAsync();
                await WaitForAppIdleAsync(page);
                await WaitForDarkThemeAsync(page);
                await page.Locator("#settings-close-button").ClickAsync();
                await page.Locator("#settings-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });

                var darkOverdueStyle = await ReadDeadlineBadgeStyleAsync(page, overdueTitle);
                var darkDueSoonStyle = await ReadDeadlineBadgeStyleAsync(page, dueSoonTitle);
                var darkFutureStyle = await ReadDeadlineBadgeStyleAsync(page, farFutureTitle);

                Assert.Equal("rgb(180, 35, 24)", darkOverdueStyle.BackgroundColor);
                Assert.Equal("rgb(255, 255, 255)", darkOverdueStyle.Color);

                Assert.Equal("rgb(17, 25, 34)", darkDueSoonStyle.BackgroundColor);
                Assert.Equal("rgb(255, 141, 130)", darkDueSoonStyle.Color);
                Assert.Equal("rgb(239, 103, 94)", darkDueSoonStyle.BorderTopColor);
                Assert.Equal("1px", darkDueSoonStyle.BorderTopWidth);

                Assert.Equal("rgb(54, 57, 62)", darkFutureStyle.BackgroundColor);
                Assert.Equal("rgb(215, 215, 215)", darkFutureStyle.Color);
                Assert.InRange(Math.Abs(darkDueSoonStyle.Height - darkFutureStyle.Height), 0, 1.01);

                // Attention and Act now continue to define overdue strictly as before today.
                await OpenTaskViewAsync(page, "attention", "Attention");
                Assert.Equal(1, await page.Locator("#task-list .task-row").CountAsync());
                Assert.Equal(1, await TaskRowShell(page, overdueTitle).CountAsync());

                await OpenTaskViewAsync(page, "actnow", "Act now");
                Assert.Equal(1, await page.Locator("#task-list .task-row").CountAsync());
                Assert.Equal(1, await TaskRowShell(page, overdueTitle).CountAsync());

                // Completed and trashed tasks must not show due-soon or overdue styling.
                await fixture.SendBridgeAsync("task.complete", new { id = dueTodayTaskId });
                await fixture.SendBridgeAsync("task.trash", new { taskIds = new[] { dueSoonTaskId } });

                await OpenTaskViewAsync(page, "completed", "Completed");
                await AssertDeadlineBadgeClassesAsync(page, dueTodayTitle, hasOverdue: false, hasDueSoon: false);

                await OpenTaskViewAsync(page, "all", "All");
                await AssertDeadlineBadgeClassesAsync(page, dueTodayTitle, hasOverdue: false, hasDueSoon: false);
                await AssertDeadlineBadgeClassesAsync(page, overdueTitle, hasOverdue: true, hasDueSoon: false);

                await OpenTaskViewAsync(page, "trash", "Trash", dispatchClick: true);
                await AssertDeadlineBadgeClassesAsync(page, dueSoonTitle, hasOverdue: false, hasDueSoon: false);
            });
    }

    [Fact]
    public async Task UpcomingDeadlineSetting_UpdatesQueueImmediatelySupportsZeroAndPersistsAcrossReload()
    {
        await RunWorkspaceTestAsync(
            "upcoming-deadline-setting",
            clock: DeadlineClock("America/Los_Angeles"),
            width: 1500,
            height: 960,
            failOnConsoleErrors: true,
            test: async (page, fixture) =>
            {
                await DismissFirstRunPromptAsync(page);

                // The wire format always uses Gregorian dates, including under a Buddhist calendar.
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");
                var today = DeadlineTestTime.Date;
                const string overdueTitle = "Overdue stays red";
                const string dueTodayTitle = "Due today toggles with N";
                const string dueIn13Title = "Due in 13 days toggles with N";
                const string dueIn14Title = "Due in 14 days turns soon at 30";
                const string dueIn29Title = "Due in 29 days turns soon at 30";
                const string dueIn30Title = "Due in 30 days stays gray at 30";

                await CreateTaskWithDeadlineAsync(fixture, overdueTitle, today.AddDays(-1));
                await CreateTaskWithDeadlineAsync(fixture, dueTodayTitle, today);
                await CreateTaskWithDeadlineAsync(fixture, dueIn13Title, today.AddDays(13));
                await CreateTaskWithDeadlineAsync(fixture, dueIn14Title, today.AddDays(14));
                await CreateTaskWithDeadlineAsync(fixture, dueIn29Title, today.AddDays(29));
                await CreateTaskWithDeadlineAsync(fixture, dueIn30Title, today.AddDays(30));

                await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
                await WaitForAppStartedAsync(page);
                await WaitForAppIdleAsync(page);

                await OpenAppearancePreferencesAsync(page);
                var input = page.Locator("#upcoming-deadline-days");
                Assert.Equal("14", await input.InputValueAsync());

                // Change N from 14 -> 30 and verify immediate queue update + persistence.
                await input.FillAsync("30");
                await input.PressAsync("Enter");
                await WaitForAppIdleAsync(page);
                Assert.Equal("Upcoming deadline preference saved", await page.Locator("#save-status").TextContentAsync());

                await AssertDeadlineBadgeClassesAsync(page, dueIn14Title, hasOverdue: false, hasDueSoon: true);
                await AssertDeadlineBadgeClassesAsync(page, dueIn29Title, hasOverdue: false, hasDueSoon: true);
                await AssertDeadlineBadgeClassesAsync(page, dueIn30Title, hasOverdue: false, hasDueSoon: false);

                await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
                await WaitForAppStartedAsync(page);
                await WaitForAppIdleAsync(page);
                await AssertDeadlineBadgeClassesAsync(page, dueIn14Title, hasOverdue: false, hasDueSoon: true);
                await AssertDeadlineBadgeClassesAsync(page, dueIn29Title, hasOverdue: false, hasDueSoon: true);
                await AssertDeadlineBadgeClassesAsync(page, dueIn30Title, hasOverdue: false, hasDueSoon: false);

                await OpenAppearancePreferencesAsync(page);
                Assert.Equal("30", await input.InputValueAsync());

                // Change N to 0 -> disables upcoming highlight while preserving overdue.
                await input.FillAsync("0");
                await input.PressAsync("Enter");
                await WaitForAppIdleAsync(page);
                Assert.Equal("0", await input.InputValueAsync());
                await AssertDeadlineBadgeClassesAsync(page, overdueTitle, hasOverdue: true, hasDueSoon: false);
                await AssertDeadlineBadgeClassesAsync(page, dueTodayTitle, hasOverdue: false, hasDueSoon: false);
                await AssertDeadlineBadgeClassesAsync(page, dueIn13Title, hasOverdue: false, hasDueSoon: false);

                await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
                await WaitForAppStartedAsync(page);
                await WaitForAppIdleAsync(page);
                await AssertDeadlineBadgeClassesAsync(page, overdueTitle, hasOverdue: true, hasDueSoon: false);
                await AssertDeadlineBadgeClassesAsync(page, dueTodayTitle, hasOverdue: false, hasDueSoon: false);
                await AssertDeadlineBadgeClassesAsync(page, dueIn13Title, hasOverdue: false, hasDueSoon: false);

                await OpenAppearancePreferencesAsync(page);
                Assert.Equal("0", await input.InputValueAsync());

                // Out-of-range and blank inputs normalize cleanly.
                await input.FillAsync("500");
                await input.PressAsync("Enter");
                await WaitForAppIdleAsync(page);
                Assert.Equal("365", await input.InputValueAsync());
                await AssertDeadlineBadgeClassesAsync(page, dueIn30Title, hasOverdue: false, hasDueSoon: true);

                await input.FillAsync("-3");
                await input.PressAsync("Enter");
                await WaitForAppIdleAsync(page);
                Assert.Equal("0", await input.InputValueAsync());
                await AssertDeadlineBadgeClassesAsync(page, dueTodayTitle, hasOverdue: false, hasDueSoon: false);

                await input.FillAsync("");
                await input.PressAsync("Enter");
                await WaitForAppIdleAsync(page);
                Assert.Equal("14", await input.InputValueAsync());
                await AssertDeadlineBadgeClassesAsync(page, dueIn13Title, hasOverdue: false, hasDueSoon: true);
                await AssertDeadlineBadgeClassesAsync(page, dueIn14Title, hasOverdue: false, hasDueSoon: false);
            });
    }

    private static async Task<int> CreateTaskWithDeadlineAsync(
        UiAppFixture fixture,
        string title,
        DateTime localDeadline)
    {
        await fixture.SendBridgeAsync("task.create", new
        {
            title,
            taskTypeCode = "REQUEST",
            taskPriorityCode = "NORMAL",
            body = "",
            bodyFormatCode = "HTML",
            deadline = IsoDate(localDeadline)
        });
        return (await fixture.ReadTaskEvidenceAsync(title)).TaskId;
    }

    private static async Task AssertDeadlineBadgeClassesAsync(
        IPage page,
        string taskTitle,
        bool hasOverdue,
        bool hasDueSoon)
    {
        var badge = TaskRowShell(page, taskTitle).Locator(".task-badge").Filter(new() { HasText = "Due " });
        Assert.Equal(1, await badge.CountAsync());
        var classes = await badge.EvaluateAsync<string[]>("el => Array.from(el.classList)");
        Assert.Equal(hasOverdue, classes.Contains("task-badge-overdue"));
        Assert.Equal(hasDueSoon, classes.Contains("task-badge-due-soon"));
    }

    private static async Task<BadgeStyleSnapshot> ReadDeadlineBadgeStyleAsync(IPage page, string taskTitle)
    {
        var badge = TaskRowShell(page, taskTitle).Locator(".task-badge").Filter(new() { HasText = "Due " });
        return await badge.EvaluateAsync<BadgeStyleSnapshot>(
            """
            el => {
              const style = getComputedStyle(el);
              return {
                backgroundColor: style.backgroundColor,
                color: style.color,
                borderTopColor: style.borderTopColor,
                borderTopWidth: style.borderTopWidth,
                height: el.getBoundingClientRect().height
              };
            }
            """);
    }

    private sealed class BadgeStyleSnapshot
    {
        public string BackgroundColor { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;
        public string BorderTopColor { get; set; } = string.Empty;
        public string BorderTopWidth { get; set; } = string.Empty;
        public double Height { get; set; }
    }
}
