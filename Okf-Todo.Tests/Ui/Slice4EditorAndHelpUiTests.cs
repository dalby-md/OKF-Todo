using Microsoft.Playwright;

namespace Okf_Todo.UiTests;

public sealed partial class NewTaskDialogUiTests
{
    [Fact]
    public async Task Slice4_MarkdownWysiwygToolbarAndInlineLinkPopover_FormatAndPersistMarkdown()
    {
        await RunAuditCheckAsync(async (page, fixture) =>
        {
            await fixture.SendBridgeAsync(
                "editor.preference.save",
                new { bodyFormatCode = "MARKDOWN", markdownEditType = "WYSIWYG", editorHeight = 380 });
            await page.ReloadAsync();
            await WaitForAppIdleAsync(page);

            await page.EvaluateAsync(
                "() => { window.prompt = () => { throw new Error('Synchronous window.prompt must not be called.'); }; }");

            await page.Locator("#new-task-button").ClickAsync();
            await page.Locator("#new-task-title-input").FillAsync("Slice 4 WYSIWYG toolbar check");
            await page.Locator("#new-task-save-button").ClickAsync();
            await page.Locator("#new-task-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });
            await WaitForAppIdleAsync(page);

            await page.WaitForFunctionAsync(
                "() => window.Editor && window.Editor.getMode() === 'markdown' && window.Editor.getMarkdownEditType() === 'WYSIWYG'");

            var wysiwygSurface = page.Locator("#editor-host .te-ww-container .tui-editor-contents[contenteditable='true']");
            await wysiwygSurface.WaitForAsync();
            await wysiwygSurface.ClickAsync();
            await page.Keyboard.TypeAsync("Toolbar Section");
            await page.Locator("#editor-host [data-markdown-command='heading']").ClickAsync();
            await page.WaitForFunctionAsync(
                "() => Boolean(document.querySelector('#editor-host .te-ww-container h1'))");
            Assert.False(await page.Locator("#save-button").IsDisabledAsync());

            await wysiwygSurface.PressAsync("End");
            await page.Keyboard.PressAsync("Enter");
            await page.Keyboard.TypeAsync("Important");
            await page.EvaluateAsync(
                """
                () => {
                  const host = document.querySelector('#editor-host .te-ww-container .tui-editor-contents')
                  const walker = document.createTreeWalker(host, NodeFilter.SHOW_TEXT)
                  let targetNode = null
                  while (walker.nextNode()) {
                    if (walker.currentNode.nodeValue && walker.currentNode.nodeValue.includes('Important')) {
                      targetNode = walker.currentNode
                      break
                    }
                  }
                  if (!targetNode) throw new Error('Important text node not found.')
                  const start = targetNode.nodeValue.indexOf('Important')
                  const range = document.createRange()
                  range.setStart(targetNode, start)
                  range.setEnd(targetNode, start + 'Important'.length)
                  const sel = window.getSelection()
                  sel.removeAllRanges()
                  sel.addRange(range)
                }
                """);
            await page.Locator("#editor-host [data-markdown-command='bold']").ClickAsync();
            await page.WaitForFunctionAsync(
                "() => window.Editor.getMarkdown().includes('**Important**')");

            // Undo & Redo in WYSIWYG mode
            await page.Locator("#editor-host [data-markdown-command='undo']").ClickAsync();
            await page.WaitForFunctionAsync(
                "() => !window.Editor.getMarkdown().includes('**Important**')");
            await page.Locator("#editor-host [data-markdown-command='redo']").ClickAsync();
            await page.WaitForFunctionAsync(
                "() => window.Editor.getMarkdown().includes('**Important**')");

            // Collapse caret to a fresh line and test inline link popover Escape + Insert and Table
            await page.EvaluateAsync(
                """
                () => {
                  const host = document.querySelector('#editor-host .te-ww-container .tui-editor-contents')
                  const range = document.createRange()
                  range.selectNodeContents(host)
                  range.collapse(false)
                  const sel = window.getSelection()
                  sel.removeAllRanges()
                  sel.addRange(range)
                }
                """);
            await wysiwygSurface.PressAsync("Enter");

            var linkButton = page.Locator("#editor-host [data-markdown-command='link']");
            var linkPopover = page.Locator("#editor-host .markdown-link-popover");
            var linkUrlInput = page.Locator("#editor-host .markdown-link-url-input");

            await linkButton.ClickAsync();
            Assert.True(await linkPopover.IsVisibleAsync());
            await linkUrlInput.FillAsync("https://aborted.example.com");
            await linkUrlInput.PressAsync("Escape");
            Assert.False(await linkPopover.IsVisibleAsync());
            Assert.DoesNotContain("aborted.example.com", await page.EvaluateAsync<string>("() => window.Editor.getMarkdown()"));

            await linkButton.ClickAsync();
            Assert.True(await linkPopover.IsVisibleAsync());
            await linkUrlInput.FillAsync("https://dalby.md/projects/okf-todo");
            await page.Locator("#editor-host .markdown-link-insert-button").ClickAsync();
            Assert.False(await linkPopover.IsVisibleAsync());
            await page.WaitForFunctionAsync(
                "() => window.Editor.getMarkdown().includes('https://dalby.md/projects/okf-todo')");

            await page.EvaluateAsync(
                """
                () => {
                  const host = document.querySelector('#editor-host .te-ww-container .tui-editor-contents')
                  const line = document.createElement('div')
                  line.appendChild(document.createElement('br'))
                  host.appendChild(line)
                  const range = document.createRange()
                  range.setStart(line, 0)
                  range.collapse(true)
                  const sel = window.getSelection()
                  sel.removeAllRanges()
                  sel.addRange(range)
                }
                """);
            await page.Locator("#editor-host [data-markdown-command='table']").ClickAsync();
            await page.WaitForFunctionAsync(
                "() => Boolean(document.querySelector('#editor-host .te-ww-container table'))");

            await page.Locator("#save-button").ClickAsync();
            await WaitForAppIdleAsync(page);
            Assert.Equal("Saved", await page.Locator("#save-status").TextContentAsync());

            // Also verify inline link popover Enter submission in Markdown source mode
            await page.Locator("#editor-host .te-switch-button.markdown").ClickAsync();
            await page.WaitForFunctionAsync("() => window.Editor.getMarkdownEditType() === 'MARKDOWN'");

            await page.EvaluateAsync(
                """
                () => {
                  const cm = document.querySelector('#editor-host .CodeMirror').CodeMirror
                  const lastLine = cm.lineCount() - 1
                  cm.setCursor({ line: lastLine, ch: cm.getLine(lastLine).length })
                  cm.replaceSelection('\n')
                }
                """);
            await linkButton.ClickAsync();
            await linkUrlInput.FillAsync("https://github.com/dalby-md/OKF-Todo");
            await linkUrlInput.PressAsync("Enter");
            Assert.False(await linkPopover.IsVisibleAsync());

            var markdown = await page.EvaluateAsync<string>("() => window.Editor.getMarkdown()");
            Assert.Contains("# Toolbar Section", markdown);
            Assert.Contains("**Important**", markdown);
            Assert.Contains("Column 1", markdown);
            Assert.Contains("https://dalby.md/projects/okf-todo", markdown);
            Assert.Contains("[link text](https://github.com/dalby-md/OKF-Todo)", markdown);
        });
    }

    [Fact]
    public async Task Slice4_SettingsHeadingAndHelpCrossTabAnchorsAndExternalLinks_NavigateAndRouteCleanly()
    {
        await RunAuditCheckAsync(async (page, fixture) =>
        {
            var githubBrandHref = await page.Locator(".app-brand-link").First.GetAttributeAsync("href");
            Assert.Equal("https://github.com/dalby-md/OKF-Todo", githubBrandHref);

            await page.Locator("#settings-button").ClickAsync();
            await page.Locator("#settings-overlay").WaitForAsync(new() { State = WaitForSelectorState.Visible });
            Assert.Equal("Settings", (await page.Locator("#settings-title").TextContentAsync())?.Trim());
            await page.Locator("#settings-close-button").ClickAsync();
            await page.Locator("#settings-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });

            await page.Locator("#help-button").ClickAsync();
            await page.Locator("#help-overlay").WaitForAsync(new() { State = WaitForSelectorState.Visible });
            await page.Locator("#help-content .help-document").WaitForAsync();

            var usingGuideText = await page.Locator("#help-content").TextContentAsync();
            Assert.Contains("Sort ascending", usingGuideText);
            Assert.Contains("Sort descending", usingGuideText);

            // Switch to MCP server guide and click the cross-guide anchor link into OKF layer
            await page.Locator(".help-topic-button[data-help-topic='mcp-server']").ClickAsync();
            var crossTopicAnchorLink = page.Locator(
                "#help-content a[data-help-topic-link='okf-layer'][data-help-topic-anchor='choose-how-approved-changes-are-saved']");
            await crossTopicAnchorLink.WaitForAsync();
            await crossTopicAnchorLink.ClickAsync();

            await page.WaitForFunctionAsync(
                """
                () => {
                  const activeTab = document.querySelector('.help-topic-button.is-active')
                  return activeTab?.getAttribute('data-help-topic') === 'okf-layer'
                    && document.activeElement?.id === 'choose-how-approved-changes-are-saved'
                }
                """);

            // Verify same-guide #anchor links inside #help-content scroll and focus target headings
            var lastHeadingId = await page.EvaluateAsync<string>(
                """
                () => {
                  const article = document.querySelector('#help-content .help-document')
                  const headings = [...article.querySelectorAll('h2[id]')]
                  const target = headings[headings.length - 1]
                  const link = document.createElement('a')
                  link.id = 'slice4-test-same-doc-anchor'
                  link.href = `#${target.id}`
                  link.textContent = 'Jump to last section'
                  article.prepend(link)
                  return target.id
                }
                """);
            await page.Locator("#slice4-test-same-doc-anchor").ClickAsync();
            Assert.Equal(lastHeadingId, await page.EvaluateAsync<string>("() => document.activeElement?.id || ''"));

            // Verify external https:// links inside Help route through application.externalLink.open
            await page.EvaluateAsync(
                """
                () => {
                  const article = document.querySelector('#help-content .help-document')
                  const ext = document.createElement('a')
                  ext.id = 'slice4-test-external-help-link'
                  ext.href = 'https://dalby.md/projects/okf-todo'
                  ext.setAttribute('data-external-link', 'https://dalby.md/projects/okf-todo')
                  ext.textContent = 'Project page'
                  article.prepend(ext)
                }
                """);
            var openCountBefore = fixture.BridgeMessageTypes.Count(type => type == "application.externalLink.open");
            await page.Locator("#slice4-test-external-help-link").ClickAsync();
            await page.WaitForFunctionAsync(
                "() => document.querySelector('#help-overlay') && !document.querySelector('#help-overlay').hidden");
            await WaitForAppIdleAsync(page);
            var openCountAfterHelpLink = fixture.BridgeMessageTypes.Count(type => type == "application.externalLink.open");
            Assert.Equal(openCountBefore + 1, openCountAfterHelpLink);

            await page.Locator("#help-close-button").ClickAsync();
            await page.Locator("#help-overlay").WaitForAsync(new() { State = WaitForSelectorState.Hidden });

            await page.Locator(".app-brand-link").First.ClickAsync();
            await WaitForAppIdleAsync(page);
            var openCountAfterBrandLink = fixture.BridgeMessageTypes.Count(type => type == "application.externalLink.open");
            Assert.Equal(openCountAfterHelpLink + 1, openCountAfterBrandLink);
        });
    }
}
