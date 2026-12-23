using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    [Fact]
    public async Task SettingsDataAndMaintenance_AutomaticBackupsControlsManageFolderRetentionToggleAndHelp()
    {
        await RunWorkspaceTestAsync(
            "auto-backup-settings-ui",
            async (page, fixture) =>
            {
                var defaultBackupDir = Path.Combine(fixture.TestDirectory, "Backups");
                var customBackupDir = Path.Combine(fixture.TestDirectory, "OneDriveBackups");
                Directory.CreateDirectory(customBackupDir);

                await page.Locator("#settings-button").ClickAsync();
                await page.Locator("#settings-overlay:not([hidden])").WaitForAsync();
                await page.Locator("[data-preference-section='database']").ClickAsync();
                await WaitForAppIdleAsync(page);

                // 1. Default state: enabled, 14 daily backups, sibling Backups folder, reset button hidden.
                Assert.True(await page.Locator("#auto-backup-enabled").IsCheckedAsync());
                var databasePanelText = await page.Locator("[data-preference-panel='database']").TextContentAsync() ?? string.Empty;
                Assert.Contains("Daily backups to keep", databasePanelText);
                Assert.DoesNotContain("snapshot", databasePanelText, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(
                    "true",
                    await page.Locator("[data-preference-select='auto-backup-retention'] .preference-choice[data-value='14']")
                        .GetAttributeAsync("aria-pressed"));
                Assert.Equal(defaultBackupDir, await page.Locator("#auto-backup-directory").TextContentAsync());
                Assert.True(await page.Locator("#auto-backup-reset-folder-button").IsHiddenAsync());
                Assert.Contains(
                    "Automatic backups are active",
                    await page.Locator("#auto-backup-status").TextContentAsync());

                // 2. Choose custom folder -> immediately writes daily backup and reveals "Use default folder".
                fixture.SetNextPickedAutoBackupDirectory(customBackupDir);
                await page.Locator("#auto-backup-choose-folder-button").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal(customBackupDir, await page.Locator("#auto-backup-directory").TextContentAsync());
                Assert.False(await page.Locator("#auto-backup-reset-folder-button").IsHiddenAsync());
                Assert.Contains("okf-todo-daily-", await page.Locator("#auto-backup-status").TextContentAsync());
                Assert.Single(Directory.GetFiles(customBackupDir, "okf-todo-daily-*.db"));

                // 3. Cancelled folder dialog leaves the custom folder intact.
                fixture.SetNextPickedAutoBackupDirectory(null);
                await page.Locator("#auto-backup-choose-folder-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(customBackupDir, await page.Locator("#auto-backup-directory").TextContentAsync());
                Assert.Equal("Folder selection cancelled.", await page.Locator("#auto-backup-status").TextContentAsync());

                // 4. Change retention to 30, reload page, and verify persistence.
                await page.Locator("[data-preference-select='auto-backup-retention'] .preference-choice[data-value='30']")
                    .ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(
                    "true",
                    await page.Locator("[data-preference-select='auto-backup-retention'] .preference-choice[data-value='30']")
                        .GetAttributeAsync("aria-pressed"));

                await page.ReloadAsync(new PageReloadOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
                await WaitForAppStartedAsync(page);
                await page.Locator("#settings-button").ClickAsync();
                await page.Locator("[data-preference-section='database']").ClickAsync();
                await WaitForAppIdleAsync(page);

                Assert.Equal(customBackupDir, await page.Locator("#auto-backup-directory").TextContentAsync());
                Assert.Equal(
                    "true",
                    await page.Locator("[data-preference-select='auto-backup-retention'] .preference-choice[data-value='30']")
                        .GetAttributeAsync("aria-pressed"));

                // 5. Reset back to default folder -> creates daily backup in default folder and hides reset button.
                await page.Locator("#auto-backup-reset-folder-button").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.Equal(defaultBackupDir, await page.Locator("#auto-backup-directory").TextContentAsync());
                Assert.True(await page.Locator("#auto-backup-reset-folder-button").IsHiddenAsync());
                Assert.Single(Directory.GetFiles(defaultBackupDir, "okf-todo-daily-*.db"));

                // 6. Toggle off -> retention buttons disable and status updates; toggle back on -> re-enabled.
                await page.Locator("#auto-backup-enabled").SetCheckedAsync(false);
                await WaitForAppIdleAsync(page);
                Assert.False(await page.Locator("#auto-backup-enabled").IsCheckedAsync());
                Assert.Equal("Automatic backups are turned off.", await page.Locator("#auto-backup-status").TextContentAsync());
                Assert.True(
                    await page.Locator("[data-preference-select='auto-backup-retention'] .preference-choice[data-value='7']")
                        .IsDisabledAsync());

                await page.Locator("#auto-backup-enabled").SetCheckedAsync(true);
                await WaitForAppIdleAsync(page);
                Assert.True(await page.Locator("#auto-backup-enabled").IsCheckedAsync());
                Assert.False(
                    await page.Locator("[data-preference-select='auto-backup-retention'] .preference-choice[data-value='7']")
                        .IsDisabledAsync());

                // 7. Verify Dark theme and offline Help documentation for Automatic backups.
                await page.Locator("[data-preference-section='appearance']").ClickAsync();
                await page.Locator("[data-preference-select='color-scheme'] .preference-choice[data-value='DARK']").ClickAsync();
                await WaitForAppIdleAsync(page);
                await WaitForDarkThemeAsync(page);
                await page.Locator("[data-preference-section='database']").ClickAsync();
                await WaitForAppIdleAsync(page);
                Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.classList.contains('theme-dark')"));

                await page.Locator("#settings-close-button").ClickAsync();
                await page.Locator("#settings-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });

                await page.Keyboard.PressAsync("F1");
                await page.Locator("#help-overlay:not([hidden])").WaitForAsync();
                await page.WaitForFunctionAsync(
                    "() => document.querySelector('#help-content')?.textContent?.includes('okf-todo-daily-') === true");
                var helpText = await page.Locator("#help-content").TextContentAsync() ?? string.Empty;
                Assert.Contains("okf-todo-latest.db", helpText);
                Assert.Contains("Daily backups to keep", helpText);
                Assert.DoesNotContain("snapshot", helpText, StringComparison.OrdinalIgnoreCase);
            },
            seedSampleTasks: true);
    }
}
