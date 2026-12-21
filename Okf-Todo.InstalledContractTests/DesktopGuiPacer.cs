using System.Runtime.InteropServices;
using Microsoft.Playwright;

namespace OkfTodo.InstalledContractTests;

internal sealed class DesktopGuiPacer
{
    private const int SwRestore = 9;
    private readonly int stepDelayMs;
    private readonly int chapterDelayMs;
    private readonly int spotlightDelayMs;
    private readonly float typingDelayMs;
    private int currentChapter;
    private string currentChapterTitle = "Starting";

    public DesktopGuiPacer(IPage page, DesktopGuiMode mode, int totalChapters)
    {
        Page = page;
        Mode = mode;
        TotalChapters = totalChapters;

        if (mode == DesktopGuiMode.Watch)
        {
            stepDelayMs = DesktopGuiTestSettings.ResolveWatchStepDelayMs();
            chapterDelayMs = stepDelayMs == 0 ? 0 : Math.Max(stepDelayMs, (int)Math.Round(stepDelayMs * 1.8));
            spotlightDelayMs = stepDelayMs == 0 ? 0 : Math.Min(280, Math.Max(10, stepDelayMs / 2));
            typingDelayMs = stepDelayMs == 0 ? 0f : Math.Clamp(stepDelayMs / 25f, 2f, 35f);
        }
    }

    public IPage Page { get; }
    public DesktopGuiMode Mode { get; }
    public int TotalChapters { get; }
    public bool IsWatch => Mode == DesktopGuiMode.Watch;

    public void TryBringWindowToFront(IntPtr windowHandle)
    {
        if (!IsWatch || windowHandle == IntPtr.Zero || !OperatingSystem.IsWindows())
        {
            return;
        }

        try
        {
            if (IsIconic(windowHandle))
            {
                ShowWindow(windowHandle, SwRestore);
            }

            SetForegroundWindow(windowHandle);
        }
        catch
        {
            // Foreground activation is best-effort under Windows focus-stealing rules.
        }
    }

    public Task WaitForAppIdleAsync() =>
        Page.WaitForFunctionAsync("() => document.body && document.body.hasAttribute('data-app-idle')");

    public async Task BeginChapterAsync(int chapterNumber, string title, string summary)
    {
        currentChapter = chapterNumber;
        currentChapterTitle = title;

        if (!IsWatch)
        {
            return;
        }

        await UpdateHudAsync(summary, isVerified: false, clearRing: true);
        if (chapterDelayMs > 0)
        {
            await Task.Delay(chapterDelayMs);
        }
    }

    public async Task NoteVerifiedAsync(string summary)
    {
        if (!IsWatch)
        {
            return;
        }

        await UpdateHudAsync($"Verified: {summary}", isVerified: true, clearRing: true);
        if (stepDelayMs > 0)
        {
            await Task.Delay(stepDelayMs);
        }
    }

    public async Task ClickAsync(
        ILocator locator,
        string? description = null,
        bool waitForIdle = true,
        bool force = false)
    {
        if (IsWatch)
        {
            await HighlightLocatorAsync(locator, description);
        }

        await locator.ClickAsync(new LocatorClickOptions { Force = force });

        if (waitForIdle)
        {
            await WaitForAppIdleAsync();
        }

        if (IsWatch && stepDelayMs > 0)
        {
            await Task.Delay(stepDelayMs);
        }
    }

    public async Task CheckAsync(
        ILocator locator,
        bool isChecked = true,
        string? description = null,
        bool waitForIdle = true)
    {
        if (IsWatch)
        {
            await HighlightLocatorAsync(locator, description);
        }

        await locator.SetCheckedAsync(isChecked);

        if (waitForIdle)
        {
            await WaitForAppIdleAsync();
        }

        if (IsWatch && stepDelayMs > 0)
        {
            await Task.Delay(stepDelayMs);
        }
    }

    public async Task FillOrTypeAsync(
        ILocator locator,
        string value,
        string? description = null,
        bool humanTypeInWatch = true)
    {
        if (!IsWatch)
        {
            await locator.FillAsync(value);
            return;
        }

        await HighlightLocatorAsync(locator, description);

        if (!humanTypeInWatch || string.IsNullOrEmpty(value) || typingDelayMs <= 0f)
        {
            await locator.FillAsync(value);
        }
        else
        {
            await locator.FillAsync(string.Empty);
            await locator.PressSequentiallyAsync(
                value,
                new LocatorPressSequentiallyOptions { Delay = typingDelayMs });
        }

        if (stepDelayMs > 0)
        {
            await Task.Delay(Math.Max(15, stepDelayMs / 2));
        }
    }

    public async Task SelectByValueAsync(
        ILocator locator,
        string value,
        string? description = null,
        bool waitForIdle = true)
    {
        if (IsWatch)
        {
            await HighlightLocatorAsync(locator, description);
        }

        await locator.SelectOptionAsync(value);

        if (waitForIdle)
        {
            await WaitForAppIdleAsync();
        }

        if (IsWatch && stepDelayMs > 0)
        {
            await Task.Delay(stepDelayMs);
        }
    }

    public async Task SelectByLabelAsync(
        ILocator locator,
        string label,
        string? description = null,
        bool waitForIdle = true)
    {
        if (IsWatch)
        {
            await HighlightLocatorAsync(locator, description);
        }

        await locator.SelectOptionAsync(new SelectOptionValue { Label = label });

        if (waitForIdle)
        {
            await WaitForAppIdleAsync();
        }

        if (IsWatch && stepDelayMs > 0)
        {
            await Task.Delay(stepDelayMs);
        }
    }

    public async Task PressShortcutAsync(
        string key,
        string? description = null,
        bool waitForIdle = true)
    {
        if (IsWatch)
        {
            var label = string.IsNullOrWhiteSpace(description)
                ? $"Pressing [{key}]"
                : $"[{key}] {description}";
            await UpdateHudAsync(label, isVerified: false, clearRing: true);
            if (spotlightDelayMs > 0)
            {
                await Task.Delay(spotlightDelayMs);
            }
        }

        await Page.Keyboard.PressAsync(key);

        if (waitForIdle)
        {
            await WaitForAppIdleAsync();
        }

        if (IsWatch && stepDelayMs > 0)
        {
            await Task.Delay(stepDelayMs);
        }
    }

    public async Task FinishTourAsync(string finalSummary)
    {
        if (!IsWatch)
        {
            return;
        }

        currentChapter = TotalChapters;
        currentChapterTitle = "All GUI Checks Complete";
        await UpdateHudAsync(finalSummary, isVerified: true, clearRing: true);
        if (stepDelayMs > 0)
        {
            await Task.Delay(Math.Max(1800, stepDelayMs * 3));
        }

        await RemoveOverlayElementsAsync();
    }

    private async Task HighlightLocatorAsync(ILocator locator, string? description)
    {
        if (!string.IsNullOrWhiteSpace(description))
        {
            await UpdateHudAsync(description, isVerified: false, clearRing: false);
        }

        try
        {
            await locator.ScrollIntoViewIfNeededAsync(new LocatorScrollIntoViewIfNeededOptions { Timeout = 3000 });
            var box = await locator.BoundingBoxAsync(new LocatorBoundingBoxOptions { Timeout = 3000 });
            if (box is not null && box.Width > 0 && box.Height > 0)
            {
                await Page.EvaluateAsync(
                    """
                    rect => {
                      let ring = document.getElementById('__okf_gui_showcase_ring');
                      if (!ring) {
                        ring = document.createElement('div');
                        ring.id = '__okf_gui_showcase_ring';
                        Object.assign(ring.style, {
                          position: 'fixed',
                          zIndex: '2147483647',
                          pointerEvents: 'none',
                          borderRadius: '8px',
                          border: '2px solid #f59e0b',
                          boxShadow: '0 0 0 4px rgba(245, 158, 11, 0.26)',
                          transition: 'all 100ms ease-out',
                          opacity: '0'
                        });
                        document.documentElement.appendChild(ring);
                      }
                      const pad = 3;
                      ring.style.left = `${Math.max(0, Math.round(rect.x - pad))}px`;
                      ring.style.top = `${Math.max(0, Math.round(rect.y - pad))}px`;
                      ring.style.width = `${Math.round(rect.width + pad * 2)}px`;
                      ring.style.height = `${Math.round(rect.height + pad * 2)}px`;
                      ring.style.opacity = '1';
                    }
                    """,
                    new { x = box.X, y = box.Y, width = box.Width, height = box.Height });

                if (spotlightDelayMs > 0)
                {
                    await Task.Delay(spotlightDelayMs);
                }
            }
        }
        catch
        {
            // Spotlight highlight is purely visual and must never fail an assertion.
        }
    }

    private async Task UpdateHudAsync(string statusLine, bool isVerified, bool clearRing)
    {
        try
        {
            await Page.EvaluateAsync(
                """
                payload => {
                  let hud = document.getElementById('__okf_gui_showcase_hud');
                  if (!hud) {
                    hud = document.createElement('div');
                    hud.id = '__okf_gui_showcase_hud';
                    Object.assign(hud.style, {
                      position: 'fixed',
                      right: '16px',
                      bottom: '16px',
                      zIndex: '2147483646',
                      pointerEvents: 'none',
                      maxWidth: '430px',
                      padding: '10px 14px',
                      borderRadius: '10px',
                      background: 'rgba(15, 23, 42, 0.92)',
                      color: '#f8fafc',
                      boxShadow: '0 10px 28px rgba(0, 0, 0, 0.34)',
                      fontFamily: '"Segoe UI", system-ui, sans-serif',
                      lineHeight: '1.38'
                    });
                    const eyebrow = document.createElement('div');
                    eyebrow.id = '__okf_gui_showcase_hud_eyebrow';
                    Object.assign(eyebrow.style, {
                      fontSize: '11px',
                      fontWeight: '700',
                      letterSpacing: '0.04em',
                      textTransform: 'uppercase'
                    });
                    const body = document.createElement('div');
                    body.id = '__okf_gui_showcase_hud_body';
                    Object.assign(body.style, {
                      fontSize: '13px',
                      fontWeight: '500',
                      marginTop: '3px'
                    });
                    hud.append(eyebrow, body);
                    document.documentElement.appendChild(hud);
                  }
                  hud.style.border = payload.isVerified
                    ? '1px solid rgba(34, 197, 94, 0.72)'
                    : '1px solid rgba(56, 189, 248, 0.48)';
                  const eyebrowEl = document.getElementById('__okf_gui_showcase_hud_eyebrow');
                  const bodyEl = document.getElementById('__okf_gui_showcase_hud_body');
                  if (eyebrowEl) {
                    eyebrowEl.style.color = payload.isVerified ? '#4ade80' : '#38bdf8';
                    eyebrowEl.textContent = payload.header;
                  }
                  if (bodyEl) {
                    bodyEl.textContent = payload.status;
                  }
                  if (payload.clearRing) {
                    const ring = document.getElementById('__okf_gui_showcase_ring');
                    if (ring) {
                      ring.style.opacity = '0';
                    }
                  }
                }
                """,
                new
                {
                    header = $"Chapter {currentChapter} / {TotalChapters} - {currentChapterTitle}",
                    status = statusLine,
                    isVerified,
                    clearRing
                });
        }
        catch
        {
            // HUD rendering is purely visual and must never block test progress.
        }
    }

    private async Task RemoveOverlayElementsAsync()
    {
        try
        {
            await Page.EvaluateAsync(
                """
                () => {
                  document.getElementById('__okf_gui_showcase_hud')?.remove();
                  document.getElementById('__okf_gui_showcase_ring')?.remove();
                }
                """);
        }
        catch
        {
            // Window may already be closing.
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);
}
