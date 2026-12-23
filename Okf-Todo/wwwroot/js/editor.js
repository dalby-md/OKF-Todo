(function (window, document) {
  const changedCallbacks = []
  const defaultSelector = '#text-body'

  let activeAdapter = null
  let activeMode = 'html'
  let activeInitialization = 0
  let editorChangeQueue = Promise.resolve()
  let activeColorScheme = 'LIGHT'
  let activeBaseFontSize = 16
  let pickImage = null
  let handleShortcut = null
  const loadedAssets = new Map()

  function normalizeBaseFontSize(fontSize) {
    const numericFontSize = Number(fontSize)
    return Number.isFinite(numericFontSize) && numericFontSize > 0
      ? numericFontSize
      : 16
  }

  function ensureStyle(href) {
    if (document.querySelector(`link[href="${href}"]`)) {
      return
    }

    const link = document.createElement('link')
    link.rel = 'stylesheet'
    link.href = href
    document.head.appendChild(link)
  }

  function loadScript(src) {
    if (loadedAssets.has(src)) {
      return loadedAssets.get(src)
    }

    const promise = new Promise(function (resolve, reject) {
      const script = document.createElement('script')
      const timeoutId = window.setTimeout(function () {
        loadedAssets.delete(src)
        reject(new Error(`Timed out loading ${src}.`))
      }, 15000)

      script.src = src
      script.onload = function () {
        window.clearTimeout(timeoutId)
        resolve()
      }
      script.onerror = function () {
        window.clearTimeout(timeoutId)
        loadedAssets.delete(src)
        reject(new Error(`Could not load ${src}.`))
      }
      document.head.appendChild(script)
    })

    loadedAssets.set(src, promise)
    return promise
  }

  const allowedUriPattern = /^(?:(?:https?|mailto|app|blob):|data:image\/(?:png|jpe?g|gif|webp);base64,|[^a-z]|[a-z+.\-]+(?:[^a-z+.\-:]|$))/i

  const tinyMceAssetVersion = '6.8.6'
  const toastUiAssetVersion = '20261219-2'
  const domPurifyAssetVersion = '3.5.1'

  async function ensureDomPurifyLoaded() {
    if (!window.DOMPurify) {
      await loadScript(`/js/purify.min.js?v=${domPurifyAssetVersion}`)
    }
  }

  function sanitizeHtml(dirtyHtml) {
    const input = String(dirtyHtml || '')
    if (!input) {
      return ''
    }

    const purified = window.DOMPurify && typeof window.DOMPurify.sanitize === 'function'
      ? window.DOMPurify.sanitize(input, {
          ALLOWED_URI_REGEXP: allowedUriPattern,
          ADD_ATTR: ['target', 'data-app-src']
        })
      : input

    const template = document.createElement('template')
    template.innerHTML = purified
    template.content.querySelectorAll('img').forEach(function (image) {
      const src = (image.getAttribute('src') || '').trim()
      if (!/^(?:app:\/\/image\/\d+|blob:|data:image\/(?:png|jpe?g|gif|webp);base64,)/i.test(src)) {
        image.removeAttribute('src')
      }
    })
    template.content.querySelectorAll('a[target]').forEach(function (anchor) {
      anchor.setAttribute('rel', 'noopener noreferrer')
    })

    return template.innerHTML
  }

  async function ensureToastUiLoaded() {
    await ensureDomPurifyLoaded()
    ensureStyle(`/codemirror/codemirror.css?v=${toastUiAssetVersion}`)
    ensureStyle(`/toastui/toastui-editor.css?v=${toastUiAssetVersion}`)

    if (!window.CodeMirror) {
      await loadScript(`/codemirror/codemirror.js?v=${toastUiAssetVersion}`)
    }

    await loadScript(`/codemirror/xml.js?v=${toastUiAssetVersion}`)
    await loadScript(`/codemirror/markdown.js?v=${toastUiAssetVersion}`)
    await loadScript(`/codemirror/gfm.js?v=${toastUiAssetVersion}`)

    if (!window.toastui || !window.toastui.Editor) {
      await loadScript(`/toastui/toastui-editor.js?v=${toastUiAssetVersion}`)
    }
  }

  async function ensureTinyMceLoaded() {
    if (!window.tinymce) {
      await loadScript(`/tinymce/tinymce.min.js?v=${tinyMceAssetVersion}`)
    }
  }

  function notifyChanged() {
    changedCallbacks.forEach(function (callback) {
      callback()
    })
  }

  function requireAdapter() {
    if (!activeAdapter) {
      throw new Error('Editor is not initialized.')
    }

    return activeAdapter
  }

  function notifyShortcut(event) {
    if (typeof handleShortcut === 'function') {
      handleShortcut(event)
    }
  }

  async function renderMarkdown(markdown) {
    await ensureToastUiLoaded()

    if (!window.toastui || !window.toastui.Editor || typeof window.toastui.Editor.factory !== 'function') {
      throw new Error('TOAST UI Markdown viewer is unavailable.')
    }

    const host = document.createElement('div')
    const viewer = window.toastui.Editor.factory({
      el: host,
      viewer: true,
      initialValue: String(markdown || ''),
      customHTMLSanitizer: sanitizeHtml,
      usageStatistics: false
    })
    const html = sanitizeHtml(host.innerHTML)

    if (viewer && typeof viewer.destroy === 'function') {
      viewer.destroy()
    }

    return html
  }

  async function markdownToHtml(markdown) {
    const input = String(markdown || '')
    if (!input) {
      return ''
    }

    const rendered = await renderMarkdown(input)
    const template = document.createElement('template')
    template.innerHTML = rendered
    const contents = template.content.querySelector('.tui-editor-contents, .toastui-editor-contents')
    return sanitizeHtml(contents ? contents.innerHTML : rendered).trim()
  }

  function getElementId(selector) {
    return selector.replace(/^#/, '')
  }

  function getHost(options) {
    const hostSelector = options.hostSelector || '#editor-host'
    const host = document.querySelector(hostSelector)

    if (!host) {
      throw new Error(`Editor host '${hostSelector}' was not found.`)
    }

    return host
  }

  function encodeAttribute(value) {
    return String(value)
      .replace(/&/g, '&amp;')
      .replace(/"/g, '&quot;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
  }

  function encodeText(value) {
    return String(value)
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
  }

  function escapeMarkdown(value) {
    return String(value || '').replace(/([\\`*_{}[\]()#+\-.!|>])/g, '\\$1')
  }

  function toAttributeHtml(attributes) {
    return Object.keys(attributes || {})
      .filter(function (name) {
        return attributes[name] !== null && attributes[name] !== undefined
      })
      .map(function (name) {
        return `${name}="${encodeAttribute(attributes[name])}"`
      })
      .join(' ')
  }

  async function pickAndInsertImage(callback) {
    if (typeof pickImage !== 'function') {
      throw new Error('Image picker is not configured.')
    }

    const image = await pickImage()

    if (!image || !image.src) {
      return
    }

    callback(image.src, image.attributes || {})
  }

  function wrapSelection(editor, before, after, placeholder) {
    const codeMirror = typeof editor.getCodeMirror === 'function' ? editor.getCodeMirror() : null

    if (!codeMirror) {
      editor.insertText(`${before}${placeholder || ''}${after}`)
      return
    }

    const selectedText = codeMirror.getSelection() || placeholder || ''
    codeMirror.replaceSelection(`${before}${selectedText}${after}`)
    codeMirror.focus()
  }

  function insertMarkdown(editor, text) {
    const codeMirror = typeof editor.getCodeMirror === 'function' ? editor.getCodeMirror() : null

    if (codeMirror) {
      codeMirror.replaceSelection(text)
      codeMirror.focus()
      return
    }

    editor.insertText(text)
  }

  function icon(name) {
    const icons = {
      undo: '<path d="M3 7v6h6"></path><path d="M21 17a9 9 0 0 0-15-6.7L3 13"></path>',
      redo: '<path d="M21 7v6h-6"></path><path d="M3 17a9 9 0 0 1 15-6.7l3 2.7"></path>',
      heading: '<path d="M6 4v16"></path><path d="M18 4v16"></path><path d="M6 12h12"></path>',
      bold: '<path d="M7 4h6a4 4 0 0 1 0 8H7z"></path><path d="M7 12h7a4 4 0 0 1 0 8H7z"></path>',
      italic: '<path d="M19 4h-9"></path><path d="M14 20H5"></path><path d="M15 4 9 20"></path>',
      ul: '<path d="M8 6h13"></path><path d="M8 12h13"></path><path d="M8 18h13"></path><path d="M3 6h.01"></path><path d="M3 12h.01"></path><path d="M3 18h.01"></path>',
      ol: '<path d="M10 6h11"></path><path d="M10 12h11"></path><path d="M10 18h11"></path><path d="M4 6h1v4"></path><path d="M4 10h2"></path><path d="M4 14h2l-2 4h2"></path>',
      quote: '<path d="M3 21c3 0 7-1 7-8V5H4v8h3c0 3-1 5-4 5z"></path><path d="M14 21c3 0 7-1 7-8V5h-6v8h3c0 3-1 5-4 5z"></path>',
      link: '<path d="M10 13a5 5 0 0 0 7.1 0l2-2a5 5 0 0 0-7.1-7.1l-1.1 1.1"></path><path d="M14 11a5 5 0 0 0-7.1 0l-2 2a5 5 0 0 0 7.1 7.1l1.1-1.1"></path>',
      image: '<rect x="3" y="5" width="18" height="14" rx="2"></rect><circle cx="8.5" cy="10.5" r="1.5"></circle><path d="m21 15-5-5L5 21"></path>',
      table: '<rect x="3" y="4" width="18" height="16" rx="2"></rect><path d="M3 10h18"></path><path d="M9 4v16"></path><path d="M15 4v16"></path>',
      code: '<path d="m8 9-4 3 4 3"></path><path d="m16 9 4 3-4 3"></path><path d="m14 4-4 16"></path>'
    }

    return `<svg class="toolbar-icon" aria-hidden="true" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">${icons[name]}</svg>`
  }

  function toolbarButton(command, label, iconName) {
    return `<button type="button" data-markdown-command="${command}" title="${label}" aria-label="${label}">${icon(iconName)}<span class="sr-only">${label}</span></button>`
  }

  // Runs editor creation and removal strictly one after another. A failed change does not
  // block the next one (the queue itself never rejects); its error still reaches the
  // caller that requested it.
  function runEditorChange(change) {
    const result = editorChangeQueue.then(change)
    editorChangeQueue = result.then(function () {}, function () {})
    return result
  }

  function destroyActiveAdapter() {
    if (!activeAdapter) {
      return
    }

    activeAdapter.destroy()
    activeAdapter = null
  }

  function setHostEditorHeight(host, height) {
    const nextHeight = Math.round(Number(height))
    if (!Number.isFinite(nextHeight) || nextHeight <= 0) {
      return null
    }

    host.style.setProperty('--editor-height', `${nextHeight}px`)
    host.style.height = `${nextHeight}px`
    host.style.minHeight = `${nextHeight}px`
    return nextHeight
  }

  function clearHostEditorHeight(host) {
    host.style.removeProperty('--editor-height')
    host.style.height = ''
    host.style.minHeight = ''
  }

  function getOuterBlockSize(element) {
    if (!element) {
      return 0
    }

    const rect = element.getBoundingClientRect()
    const style = window.getComputedStyle(element)
    const marginTop = parseFloat(style.marginTop) || 0
    const marginBottom = parseFloat(style.marginBottom) || 0

    return Math.ceil(rect.height + marginTop + marginBottom)
  }

  function getToastUiEditorHeight(host, totalHeight) {
    const toolbarHeight = getOuterBlockSize(host.querySelector('.markdown-toolbar'))
    return Math.max(120, totalHeight - toolbarHeight)
  }

  function createTinyMceAdapter(options) {
    let editor = null
    let readOnly = false
    let baseFontSize = normalizeBaseFontSize(options.baseFontSize || activeBaseFontSize)
    const selector = options.selector || defaultSelector
    const elementId = getElementId(selector)
    const host = getHost(options)

    host.innerHTML = `
      <div class="editor-loading" role="status">Loading editor...</div>
      <textarea id="${encodeAttribute(elementId)}"></textarea>
    `
    const textarea = document.querySelector(selector)
    if (!textarea) {
      throw new Error('Editor textarea was not created.')
    }

    textarea.value = options.initialContent || ''

    function applyColorScheme(colorScheme) {
      if (!editor || typeof editor.getBody !== 'function') {
        return
      }

      const body = editor.getBody()
      const isDark = String(colorScheme || '').toUpperCase() === 'DARK'
      body.style.setProperty('color', isDark ? '#edf3f6' : '#202124')
      body.style.setProperty('background-color', isDark ? '#111922' : '#ffffff')
    }

    function applyBaseFontSize(fontSize) {
      baseFontSize = normalizeBaseFontSize(fontSize)
      if (!editor || typeof editor.getBody !== 'function') {
        return
      }

      editor.getBody().style.setProperty('font-size', `${baseFontSize}px`)
    }

    function applyReadOnlyDomState() {
      host.classList.toggle('is-read-only', readOnly)

      if (!editor) {
        return
      }

      const body = typeof editor.getBody === 'function' ? editor.getBody() : null
      if (body) {
        body.setAttribute('contenteditable', String(!readOnly))
        body.setAttribute('aria-readonly', String(readOnly))
      }

      const container = typeof editor.getContainer === 'function'
        ? editor.getContainer()
        : null
      if (container) {
        container.querySelectorAll('.tox-toolbar button').forEach(function (button) {
          button.disabled = readOnly
          button.setAttribute('aria-disabled', String(readOnly))
        })
      }
    }

    function applyReadOnlyState() {
      if (editor) {
        editor.mode.set(readOnly ? 'readonly' : 'design')
      }
      applyReadOnlyDomState()
    }

    return {
      initialize: async function () {
        await ensureTinyMceLoaded()

        const editors = await window.tinymce.init({
          target: textarea,
          base_url: options.baseUrl || '/tinymce',
          suffix: '.min',
          cache_suffix: `?v=${tinyMceAssetVersion}`,
          menubar: false,
          branding: false,
          promotion: false,
          plugins: 'image link lists',
          toolbar:
            'undo redo | blocks | bold italic underline | bullist numlist | blockquote | link image',
          automatic_uploads: true,
          file_picker_types: 'image',
          file_picker_callback: pickAndInsertImage,
          images_upload_handler: async function (blobInfo) {
            if (typeof pickImage !== 'function') {
              throw new Error('Image upload is not configured.')
            }

            const image = await pickImage(blobInfo.blob())
            return image.src
          },
          height: options.minHeight || 420,
          resize: false,
          content_style: options.contentStyle || '',
          setup: function (tinyEditor) {
            editor = tinyEditor
            tinyEditor.on('init', function () {
              applyColorScheme(activeColorScheme)
              applyBaseFontSize(baseFontSize)
              applyReadOnlyState()
            })
            tinyEditor.on('input change keyup paste cut undo redo setcontent', notifyChanged)
            tinyEditor.on('keydown', notifyShortcut)
          }
        })

        // Use the editor this call created. A lookup by ID could return an older editor
        // that is still registered under the same ID.
        editor = (editors || []).find(function (candidate) {
          return candidate.targetElm === textarea
        }) || null
        if (!editor || editor.removed) {
          throw new Error('TinyMCE did not attach to the editor textarea.')
        }

        applyColorScheme(activeColorScheme)
        applyBaseFontSize(baseFontSize)
        applyReadOnlyState()

        const loading = host.querySelector('.editor-loading')
        if (loading) {
          loading.remove()
        }
      },

      load: function (html) {
        editor.setContent(html || '')
      },

      getHtml: function () {
        return editor.getContent({ format: 'html' })
      },

      getMarkdown: function () {
        return ''
      },

      getMarkdownEditType: function () {
        return 'MARKDOWN'
      },

      insertImage: function (src, attributes) {
        if (readOnly) return
        const imageAttributes = Object.assign({}, attributes || {}, { src })
        const attributeHtml = toAttributeHtml(imageAttributes)
        editor.insertContent(`<img ${attributeHtml}>`)
      },

      insertLink: function (url, text) {
        if (readOnly) return
        const selectedText = text || editor.selection.getContent({ format: 'text' }) || url
        editor.insertContent(`<a href="${encodeAttribute(url)}">${encodeText(selectedText)}</a>`)
      },

      getSelectedText: function () {
        return editor.selection.getContent({ format: 'text' })
      },

      setSelectedText: function (text) {
        if (readOnly) return
        editor.insertContent(encodeText(text || ''))
      },

      execute: function (command, value) {
        if (readOnly) return
        editor.execCommand(command, false, value)
      },

      setReadOnly: function (value) {
        readOnly = value === true
        applyReadOnlyState()
        window.requestAnimationFrame(applyReadOnlyDomState)
      },

      setColorScheme: function (colorScheme) {
        applyColorScheme(colorScheme)
      },

      setBaseFontSize: function (fontSize) {
        applyBaseFontSize(fontSize)
      },

      focus: function () {
        editor.focus()
      },

      setHeight: function (height) {
        const nextHeight = setHostEditorHeight(host, height)
        if (!nextHeight || !editor) {
          return
        }

        const container = typeof editor.getContainer === 'function'
          ? editor.getContainer()
          : null
        const contentArea = typeof editor.getContentAreaContainer === 'function'
          ? editor.getContentAreaContainer()
          : null
        const chromeHeight = container && contentArea
          ? Math.max(0, container.offsetHeight - contentArea.offsetHeight)
          : 0

        if (container) {
          container.style.height = `${nextHeight}px`
        }

        if (contentArea) {
          contentArea.style.height = `${Math.max(80, nextHeight - chromeHeight)}px`
        }
      },

      markClean: function () {
        editor.setDirty(false)
      },

      destroy: function () {
        clearHostEditorHeight(host)
        host.classList.remove('is-read-only')

        if (editor) {
          if (typeof editor.destroy === 'function') {
            editor.destroy()
          } else if (typeof editor.remove === 'function') {
            editor.remove()
          }
          editor = null
        }
        host.innerHTML = ''
      }
    }
  }

  function createToastUiAdapter(options) {
    let editor = null
    let readOnly = false
    let suppressChangeUntil = 0
    let baseFontSize = normalizeBaseFontSize(options.baseFontSize || activeBaseFontSize)
    const host = getHost(options)
    const initialMarkdownEditType = String(options.markdownEditType || '').toLowerCase() === 'wysiwyg'
      ? 'wysiwyg'
      : 'markdown'

    function suppressModeSwitchChanges() {
      suppressChangeUntil = Date.now() + 150
      if (typeof options.onMarkdownEditTypeChanging === 'function') {
        options.onMarkdownEditTypeChanging()
      }
    }

    function getCurrentMarkdownEditType() {
      if (!editor) {
        return initialMarkdownEditType === 'wysiwyg' ? 'WYSIWYG' : 'MARKDOWN'
      }

      return editor.isWysiwygMode && editor.isWysiwygMode() ? 'WYSIWYG' : 'MARKDOWN'
    }

    let savedLinkContext = null

    function isWysiwygMode() {
      return Boolean(editor && typeof editor.isWysiwygMode === 'function' && editor.isWysiwygMode())
    }

    function closeLinkPopover(restoreFocus) {
      const popover = host.querySelector('.markdown-link-popover')
      const input = host.querySelector('.markdown-link-url-input')
      savedLinkContext = null
      if (!popover || popover.hidden) {
        return
      }

      popover.hidden = true
      if (input) {
        input.value = ''
      }

      if (restoreFocus) {
        const linkButton = host.querySelector('[data-markdown-command="link"]')
        if (linkButton && !linkButton.disabled) {
          linkButton.focus()
        } else if (editor && typeof editor.focus === 'function') {
          editor.focus()
        }
      }
    }

    function openLinkPopover() {
      const popover = host.querySelector('.markdown-link-popover')
      const input = host.querySelector('.markdown-link-url-input')
      if (!popover || !input || readOnly) {
        return
      }

      const wysiwyg = isWysiwygMode()
      const squire = wysiwyg && typeof editor.getSquire === 'function' ? editor.getSquire() : null
      const codeMirror = !wysiwyg && typeof editor.getCodeMirror === 'function' ? editor.getCodeMirror() : null
      let wysiwygRange = null
      let selectedText = ''
      let markdownSelection = null

      if (squire && typeof squire.getSelection === 'function') {
        const currentRange = squire.getSelection()
        if (currentRange && typeof currentRange.cloneRange === 'function') {
          wysiwygRange = currentRange.cloneRange()
          selectedText = typeof squire.getSelectedText === 'function'
            ? squire.getSelectedText()
            : currentRange.toString()
        }
      } else if (codeMirror) {
        markdownSelection = {
          from: codeMirror.getCursor('from'),
          to: codeMirror.getCursor('to')
        }
        selectedText = codeMirror.getSelection() || ''
      }

      savedLinkContext = {
        isWysiwyg: wysiwyg,
        wysiwygRange: wysiwygRange,
        selectedText: selectedText,
        markdownSelection: markdownSelection
      }

      popover.hidden = false
      input.value = ''
      input.focus()
    }

    function submitLinkPopover() {
      const input = host.querySelector('.markdown-link-url-input')
      if (!input || readOnly) {
        return
      }

      const url = String(input.value || '').trim()
      if (!url) {
        input.focus()
        return
      }

      const context = savedLinkContext || {
        isWysiwyg: isWysiwygMode(),
        wysiwygRange: null,
        selectedText: '',
        markdownSelection: null
      }
      closeLinkPopover(false)

      if (context.isWysiwyg) {
        const squire = typeof editor.getSquire === 'function' ? editor.getSquire() : null
        if (squire) {
          if (typeof squire.focus === 'function') {
            squire.focus()
          }
          if (context.wysiwygRange && typeof squire.setSelection === 'function') {
            try {
              squire.setSelection(context.wysiwygRange)
            } catch (_) {
              // Ignore stale range if the DOM changed while the popover was open.
            }
          }
        }

        editor.exec('AddLink', {
          linkText: context.selectedText || 'link text',
          url: url
        })
        notifyChanged()
        return
      }

      const codeMirror = typeof editor.getCodeMirror === 'function' ? editor.getCodeMirror() : null
      if (codeMirror && context.markdownSelection) {
        codeMirror.setSelection(context.markdownSelection.from, context.markdownSelection.to)
      }
      wrapSelection(editor, '[', `](${url})`, 'link text')
    }

    function handlePopoverKeydown(event) {
      if (!event.target || !event.target.closest || !event.target.closest('.markdown-link-popover')) {
        return false
      }

      if (event.key === 'Escape') {
        event.preventDefault()
        event.stopPropagation()
        closeLinkPopover(true)
        return true
      }

      if (event.key === 'Enter' && event.target.classList && event.target.classList.contains('markdown-link-url-input')) {
        event.preventDefault()
        event.stopPropagation()
        submitLinkPopover()
        return true
      }

      return false
    }

    function handleHostKeydown(event) {
      if (handlePopoverKeydown(event)) {
        return
      }

      notifyShortcut(event)
    }

    function applyReadOnlyState() {
      if (readOnly) {
        closeLinkPopover(false)
      }
      host.classList.toggle('is-read-only', readOnly)
      host.querySelectorAll('[data-markdown-command]').forEach(function (button) {
        button.disabled = readOnly
      })

      if (!editor) {
        return
      }

      const codeMirror = typeof editor.getCodeMirror === 'function'
        ? editor.getCodeMirror()
        : null
      if (codeMirror && typeof codeMirror.setOption === 'function') {
        codeMirror.setOption('readOnly', readOnly)
      }

      const squire = typeof editor.getSquire === 'function'
        ? editor.getSquire()
        : null
      const root = squire && typeof squire.getRoot === 'function'
        ? squire.getRoot()
        : null
      if (root) {
        root.setAttribute('contenteditable', String(!readOnly))
        root.setAttribute('aria-readonly', String(readOnly))
      }
    }

    function applyBaseFontSize(fontSize) {
      baseFontSize = normalizeBaseFontSize(fontSize)
      host.style.setProperty('--editor-base-font-size', `${baseFontSize}px`)

      host.querySelectorAll('.CodeMirror, .tui-editor-contents').forEach(function (element) {
        element.style.setProperty('font-size', `${baseFontSize}px`)
      })

      if (!editor || typeof editor.getCodeMirror !== 'function') {
        return
      }

      const codeMirror = editor.getCodeMirror()
      if (codeMirror && typeof codeMirror.refresh === 'function') {
        codeMirror.refresh()
      }
    }

    function notifyMarkdownEditTypeChanged(markdownEditType) {
      if (typeof options.onMarkdownEditTypeChanged === 'function') {
        options.onMarkdownEditTypeChanged(markdownEditType || getCurrentMarkdownEditType())
      }
    }

    function handleModeSwitchIntent(event) {
      if (!event.target || !event.target.closest) {
        return
      }

      if (event.type === 'keydown' && event.key !== 'Enter' && event.key !== ' ') {
        return
      }

      const button = event.target.closest('.te-switch-button')
      if (!button) {
        return
      }

      suppressModeSwitchChanges()

      const markdownEditType = button.classList.contains('wysiwyg')
        ? 'WYSIWYG'
        : button.classList.contains('markdown')
          ? 'MARKDOWN'
          : null

      if (markdownEditType) {
        notifyMarkdownEditTypeChanged(markdownEditType)
      }
    }

    host.innerHTML = `
      <div class="markdown-toolbar-shell">
        <div class="markdown-toolbar" aria-label="Markdown formatting">
          ${toolbarButton('undo', 'Undo', 'undo')}
          ${toolbarButton('redo', 'Redo', 'redo')}
          ${toolbarButton('heading', 'Heading', 'heading')}
          ${toolbarButton('bold', 'Bold', 'bold')}
          ${toolbarButton('italic', 'Italic', 'italic')}
          ${toolbarButton('ul', 'Bulleted list', 'ul')}
          ${toolbarButton('ol', 'Numbered list', 'ol')}
          ${toolbarButton('quote', 'Quote', 'quote')}
          ${toolbarButton('link', 'Link', 'link')}
          ${toolbarButton('image', 'Image', 'image')}
          ${toolbarButton('table', 'Table', 'table')}
          ${toolbarButton('code', 'Code', 'code')}
        </div>
        <div class="markdown-link-popover" role="dialog" aria-label="Insert link" hidden>
          <input type="url" class="markdown-link-url-input" aria-label="Link URL" placeholder="https://example.com">
          <button type="button" class="markdown-link-insert-button">Insert</button>
          <button type="button" class="secondary-button markdown-link-cancel-button">Cancel</button>
        </div>
      </div>
      <div id="markdown-body"></div>
    `

    function bindToolbar() {
      const insertButton = host.querySelector('.markdown-link-insert-button')
      const cancelButton = host.querySelector('.markdown-link-cancel-button')
      if (insertButton) {
        insertButton.addEventListener('click', function () {
          submitLinkPopover()
        })
      }
      if (cancelButton) {
        cancelButton.addEventListener('click', function () {
          closeLinkPopover(true)
        })
      }

      host.querySelectorAll('[data-markdown-command]').forEach(function (button) {
        button.addEventListener('mousedown', function (event) {
          event.preventDefault()
        })

        button.addEventListener('click', async function () {
          if (readOnly) {
            return
          }

          const command = button.getAttribute('data-markdown-command')
          if (command === 'link') {
            const popover = host.querySelector('.markdown-link-popover')
            if (popover && !popover.hidden) {
              closeLinkPopover(true)
            } else {
              openLinkPopover()
            }
            return
          }

          closeLinkPopover(false)

          if (isWysiwygMode()) {
            const squire = typeof editor.getSquire === 'function' ? editor.getSquire() : null

            if (command === 'undo') {
              if (squire && typeof squire.undo === 'function') {
                squire.undo()
                notifyChanged()
              }
              return
            }

            if (command === 'redo') {
              if (squire && typeof squire.redo === 'function') {
                squire.redo()
                notifyChanged()
              }
              return
            }

            if (command === 'heading') {
              editor.exec('Heading', 1)
              notifyChanged()
              return
            }

            if (command === 'bold') {
              editor.exec('Bold')
              notifyChanged()
              return
            }

            if (command === 'italic') {
              editor.exec('Italic')
              notifyChanged()
              return
            }

            if (command === 'ul') {
              editor.exec('UL')
              notifyChanged()
              return
            }

            if (command === 'ol') {
              editor.exec('OL')
              notifyChanged()
              return
            }

            if (command === 'quote') {
              editor.exec('Blockquote')
              notifyChanged()
              return
            }

            if (command === 'image') {
              await pickAndInsertImage(function (src, attributes) {
                editor.exec('AddImage', {
                  altText: (attributes && attributes.alt) || 'image',
                  imageUrl: src
                })
                notifyChanged()
              })
              return
            }

            if (command === 'table') {
              if (squire && typeof squire.getSelection === 'function') {
                const range = squire.getSelection()
                if (range && !range.collapsed) {
                  range.collapse(false)
                  squire.setSelection(range)
                }
              }
              editor.exec('Table', 2, 2, ['Column 1', 'Column 2', 'Text', 'Text'])
              notifyChanged()
              return
            }

            if (command === 'code') {
              editor.exec('Code')
              notifyChanged()
            }
            return
          }

          const codeMirror = typeof editor.getCodeMirror === 'function' ? editor.getCodeMirror() : null

          if (command === 'undo' && codeMirror) {
            codeMirror.undo()
            return
          }

          if (command === 'redo' && codeMirror) {
            codeMirror.redo()
            return
          }

          if (command === 'heading') {
            insertMarkdown(editor, '# ')
            return
          }

          if (command === 'bold') {
            wrapSelection(editor, '**', '**', 'bold text')
            return
          }

          if (command === 'italic') {
            wrapSelection(editor, '*', '*', 'italic text')
            return
          }

          if (command === 'ul') {
            insertMarkdown(editor, '- ')
            return
          }

          if (command === 'ol') {
            insertMarkdown(editor, '1. ')
            return
          }

          if (command === 'quote') {
            insertMarkdown(editor, '> ')
            return
          }

          if (command === 'image') {
            await pickAndInsertImage(function (src, attributes) {
              insertMarkdown(editor, `![${escapeMarkdown((attributes && attributes.alt) || 'image')}](${src})`)
            })
            return
          }

          if (command === 'table') {
            insertMarkdown(editor, '\n| Column 1 | Column 2 |\n| --- | --- |\n| Text | Text |\n')
            return
          }

          if (command === 'code') {
            wrapSelection(editor, '`', '`', 'code')
          }
        })
      })
    }

    return {
      initialize: async function () {
        await ensureToastUiLoaded()

        if (!window.toastui || !window.toastui.Editor) {
          throw new Error(
            `TOAST UI Editor did not load. CodeMirror: ${window.CodeMirror ? 'yes' : 'no'}, toastui: ${window.toastui ? 'yes' : 'no'}.`
          )
        }

        const initialHeight = setHostEditorHeight(host, options.minHeight || 420) || 420
        const initialToastUiHeight = getToastUiEditorHeight(host, initialHeight)
        const markdownBody = host.querySelector('#markdown-body')
        if (markdownBody) {
          markdownBody.style.height = `${initialToastUiHeight}px`
        }

        editor = new window.toastui.Editor({
          el: document.querySelector('#markdown-body'),
          height: `${initialToastUiHeight}px`,
          initialEditType: initialMarkdownEditType,
          previewStyle: 'vertical',
          initialValue: options.initialContent || '',
          customHTMLSanitizer: sanitizeHtml,
          hideModeSwitch: false,
          usageStatistics: false,
          toolbarItems: [],
          hooks: {
            addImageBlobHook: async function (blob, callback) {
              if (typeof pickImage !== 'function') {
                throw new Error('Image upload is not configured.')
              }

              const image = await pickImage(blob)
              if (image && image.src) {
                callback(image.src, (image.attributes && image.attributes.alt) || 'image')
                notifyChanged()
              }

              return false
            }
          }
        })

        host.addEventListener('pointerdown', handleModeSwitchIntent, true)
        host.addEventListener('keydown', handleModeSwitchIntent, true)
        host.addEventListener('keydown', handleHostKeydown, true)

        if (options.initialHtml) {
          editor.setHtml(options.initialHtml, false)
        }

        if (initialMarkdownEditType === 'wysiwyg' && editor.isMarkdownMode && editor.isMarkdownMode()) {
          suppressModeSwitchChanges()
          editor.changeMode('wysiwyg', true)
        } else if (initialMarkdownEditType === 'markdown' && editor.isWysiwygMode && editor.isWysiwygMode()) {
          suppressModeSwitchChanges()
          editor.changeMode('markdown', true)
        }

        editor.on('changeModeBefore', function () {
          closeLinkPopover(false)
          suppressModeSwitchChanges()
        })

        editor.on('changeMode', function (mode) {
          suppressModeSwitchChanges()
          const markdownEditType = mode === 'wysiwyg' ? 'WYSIWYG' : 'MARKDOWN'
          notifyMarkdownEditTypeChanged(markdownEditType)
          window.requestAnimationFrame(function () {
            applyReadOnlyState()
            applyBaseFontSize(baseFontSize)
          })
        })

        editor.on('change', function () {
          if (Date.now() < suppressChangeUntil) {
            return
          }

          notifyChanged()
        })
        bindToolbar()
        applyBaseFontSize(baseFontSize)
        applyReadOnlyState()
      },

      load: function (markdown) {
        editor.setMarkdown(markdown || '', false)
      },

      getHtml: function () {
        return editor.getHtml()
      },

      getMarkdown: function () {
        return editor.getMarkdown()
      },

      getMarkdownEditType: function () {
        return getCurrentMarkdownEditType()
      },

      insertImage: function (src, attributes) {
        if (readOnly) return
        if (isWysiwygMode()) {
          editor.exec('AddImage', {
            altText: (attributes && attributes.alt) || 'image',
            imageUrl: src
          })
          notifyChanged()
          return
        }
        const alt = escapeMarkdown((attributes && attributes.alt) || 'image')
        editor.insertText(`![${alt}](${src})`)
      },

      insertLink: function (url, text) {
        if (readOnly) return
        const selectedText = text || this.getSelectedText() || url
        if (isWysiwygMode()) {
          editor.exec('AddLink', {
            linkText: selectedText,
            url: url
          })
          notifyChanged()
          return
        }
        editor.insertText(`[${escapeMarkdown(selectedText)}](${url})`)
      },

      getSelectedText: function () {
        return ''
      },

      setSelectedText: function (text) {
        if (readOnly) return
        editor.insertText(text || '')
      },

      execute: function (command, value) {
        if (readOnly) return
        if (command === 'Bold') {
          this.setSelectedText(`**${this.getSelectedText() || value || ''}**`)
          return
        }

        if (command === 'Italic') {
          this.setSelectedText(`*${this.getSelectedText() || value || ''}*`)
        }
      },

      setReadOnly: function (value) {
        readOnly = value === true
        applyReadOnlyState()
      },

      setColorScheme: function () {
        // TOAST UI is styled by the application theme stylesheet.
      },

      setBaseFontSize: function (fontSize) {
        applyBaseFontSize(fontSize)
      },

      focus: function () {
        editor.focus()
      },

      setHeight: function (height) {
        const nextHeight = setHostEditorHeight(host, height)
        if (!nextHeight || !editor) {
          return
        }

        const toastUiHeight = getToastUiEditorHeight(host, nextHeight)
        const markdownBody = host.querySelector('#markdown-body')
        if (markdownBody) {
          markdownBody.style.height = `${toastUiHeight}px`
        }

        if (typeof editor.setHeight === 'function') {
          editor.setHeight(toastUiHeight)
          return
        }

        const editorElement = host.querySelector('.toastui-editor-defaultUI')
          || host.querySelector('#markdown-body')
        if (editorElement) {
          editorElement.style.height = `${toastUiHeight}px`
        }
      },

      markClean: function () {
        // The application tracks dirty state through change notifications.
      },

      destroy: function () {
        clearHostEditorHeight(host)
        host.classList.remove('is-read-only')
        suppressChangeUntil = 0

        if (editor) {
          host.removeEventListener('pointerdown', handleModeSwitchIntent, true)
          host.removeEventListener('keydown', handleModeSwitchIntent, true)
          host.removeEventListener('keydown', handleHostKeydown, true)
          if (typeof editor.destroy === 'function') {
            editor.destroy()
          } else if (typeof editor.remove === 'function') {
            editor.remove()
          }
          editor = null
        }
        host.innerHTML = ''
      }
    }
  }

  window.Editor = {
    initialize: async function (options) {
      const editorOptions = options || {}
      activeMode = editorOptions.mode === 'markdown' ? 'markdown' : 'html'
      activeColorScheme = String(editorOptions.colorScheme || activeColorScheme).toUpperCase() === 'DARK'
        ? 'DARK'
        : 'LIGHT'
      activeBaseFontSize = normalizeBaseFontSize(editorOptions.baseFontSize || activeBaseFontSize)
      pickImage = editorOptions.onPickImage || null
      handleShortcut = editorOptions.onShortcut || null

      const initializationId = ++activeInitialization

      // Editors are created one at a time. Destroying a TinyMCE editor while it is still
      // initializing leaves its init promise pending forever, and its half-built editor
      // stays registered under the textarea ID, so the next editor on that ID attaches to
      // the stale one and fails. A request therefore waits for the editor before it, and a
      // request that a newer one replaced while it waited is skipped.
      return runEditorChange(async function () {
        if (initializationId !== activeInitialization) {
          return false
        }

        destroyActiveAdapter()
        const adapter = activeMode === 'markdown'
          ? createToastUiAdapter(editorOptions)
          : createTinyMceAdapter(editorOptions)

        activeAdapter = adapter

        try {
          await adapter.initialize()
        } catch (error) {
          if (activeAdapter === adapter) {
            activeAdapter = null
          }

          throw error
        }

        // A newer request replaces this editor as soon as it runs. Until then this editor
        // stays active, so the page never holds a destroyed adapter.
        return initializationId === activeInitialization
      })
    },

    getMode: function () {
      return activeMode
    },

    load: function (content) {
      requireAdapter().load(content)
    },

    getHtml: function () {
      return requireAdapter().getHtml()
    },

    getMarkdown: function () {
      return requireAdapter().getMarkdown()
    },

    getMarkdownEditType: function () {
      return requireAdapter().getMarkdownEditType()
    },

    insertImage: function (src, attributes) {
      requireAdapter().insertImage(src, attributes)
    },

    insertLink: function (url, text) {
      requireAdapter().insertLink(url, text)
    },

    getSelectedText: function () {
      return requireAdapter().getSelectedText()
    },

    setSelectedText: function (text) {
      requireAdapter().setSelectedText(text)
    },

    execute: function (command, value) {
      requireAdapter().execute(command, value)
    },

    setReadOnly: function (readOnly) {
      requireAdapter().setReadOnly(readOnly)
    },

    setColorScheme: function (colorScheme) {
      activeColorScheme = String(colorScheme || '').toUpperCase() === 'DARK' ? 'DARK' : 'LIGHT'
      if (activeAdapter && typeof activeAdapter.setColorScheme === 'function') {
        activeAdapter.setColorScheme(activeColorScheme)
      }
    },

    setBaseFontSize: function (fontSize) {
      activeBaseFontSize = normalizeBaseFontSize(fontSize)
      if (activeAdapter && typeof activeAdapter.setBaseFontSize === 'function') {
        activeAdapter.setBaseFontSize(activeBaseFontSize)
      }
    },

    setHeight: function (height) {
      requireAdapter().setHeight(height)
    },

    focus: function () {
      requireAdapter().focus()
    },

    markClean: function () {
      requireAdapter().markClean()
    },

    preloadHtml: function () {
      return ensureTinyMceLoaded()
    },

    renderMarkdown: renderMarkdown,

    markdownToHtml: markdownToHtml,

    sanitizeHtml: sanitizeHtml,

    onChanged: function (callback) {
      changedCallbacks.push(callback)
    },

    // Removes the editor and shows placeholderHtml in the host, once any editor that is
    // still initializing has finished. Pending initialize requests are skipped.
    destroy: function (placeholderHtml) {
      const initializationId = ++activeInitialization
      return runEditorChange(function () {
        if (initializationId !== activeInitialization) {
          return
        }

        destroyActiveAdapter()
        if (placeholderHtml != null) {
          const host = document.querySelector('#editor-host')
          if (host) {
            host.innerHTML = placeholderHtml
          }
        }
      })
    }
  }
})(window, document)
