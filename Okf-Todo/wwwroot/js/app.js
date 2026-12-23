(function ($) {
  const pendingRequests = new Map()
  const bridgeTimeoutMs = 15000
  const imageBridgeTimeoutMs = 120000
  const viewLabels = {
    all: 'All',
    active: 'Active',
    ready: 'Ready',
    starred: 'Starred',
    attention: 'Attention',
    actnow: 'Act now',
    waiting: 'Waiting',
    completed: 'Completed',
    trash: 'Trash'
  }
  const viewDescriptions = {
    active: 'All active tasks, including tasks that are waiting',
    ready: 'Active tasks that are not waiting',
    starred: 'Tasks you marked for focus',
    attention: 'Review all urgent or overdue active tasks, including those waiting for someone or something. Use Act now to see only those that are not waiting. Overdue means before today; due today is not overdue.',
    actnow: 'Urgent or overdue active tasks that are not waiting. Due today is not overdue.',
    waiting: 'Active tasks waiting for a person, response, or other event',
    completed: 'Tasks that have been completed',
    all: 'Active, completed, and cancelled tasks',
    trash: 'Deleted tasks that can be restored or removed permanently'
  }
  const defaultTaskSortMode = 'ATTENTION'
  const defaultTaskSortDirection = 'ASC'
  const taskSortDirectionCodes = {
    ascending: 'ASC',
    descending: 'DESC'
  }
  const legacyTaskSortModes = {
    STALE_FIRST: 'RECENTLY_UPDATED',
    OLDEST_CREATED: 'NEWEST_CREATED',
    TITLE_DESC: 'TITLE_ASC'
  }
  const taskSortGroups = [
    {
      label: 'Focus',
      options: [
        { code: 'ATTENTION', label: 'Triage order', description: 'Shows work in this order: overdue, urgent, ready active work, waiting, can wait, then finished. Within each group, earlier deadlines come first.' },
        { code: 'PRIORITY', label: 'Priority', description: 'Your configured priority order, then due date.' },
        { code: 'DUE_DATE', label: 'Due date', description: 'Earliest deadlines first; undated work stays visible.' },
        { code: 'WAITING_LONGEST', label: 'Waiting since', description: 'Sort by how long the task has been waiting.' }
      ]
    },
    {
      label: 'Activity',
      options: [
        { code: 'RECENTLY_UPDATED', label: 'Updated', description: 'Sort by when work last changed.' },
        { code: 'NEWEST_CREATED', label: 'Created', description: 'Sort by when work was captured.' }
      ]
    },
    {
      label: 'Organize',
      options: [
        { code: 'TITLE_ASC', label: 'Title', description: 'Sort tasks alphabetically.' },
        { code: 'TASK_TYPE', label: 'Task type', description: 'Group errors, investigations, requests, and notes.' },
        { code: 'STATUS', label: 'Status order', description: 'Groups tasks by their configured status order—Active, Completed, then Cancelled by default. Mainly useful in All.' }
      ]
    }
  ]
  const taskSortOptions = taskSortGroups.reduce(function (options, group) {
    return options.concat(group.options)
  }, [])
  const taskExportColumns = [
    { code: 'ID', label: 'ID', icon: '&#xE943;', kind: 'number' },
    { code: 'TITLE', label: 'Title', icon: '&#xE8D2;', kind: 'text' },
    { code: 'LIST', label: 'List', icon: '&#xEA37;', kind: 'lookup' },
    { code: 'TYPE', label: 'Type', icon: '&#xE8EC;', kind: 'lookup' },
    { code: 'STATUS', label: 'Status', icon: '&#xE73E;', kind: 'lookup' },
    { code: 'PRIORITY', label: 'Priority', icon: '&#xE7C1;', kind: 'lookup' },
    { code: 'DEADLINE', label: 'Deadline', icon: '&#xE787;', kind: 'date' },
    { code: 'WAITING_FOR', label: 'Waiting for', icon: '&#xE823;', kind: 'text' },
    { code: 'OWNER', label: 'Owner', icon: '&#xE77B;', kind: 'text' },
    { code: 'RESPONSIBLE', label: 'Responsible', icon: '&#xE716;', kind: 'text' },
    { code: 'SOURCE', label: 'Source', icon: '&#xE71B;', kind: 'lookup' },
    { code: 'TAGS', label: 'Tags', icon: '&#xE8EC;', kind: 'text' },
    { code: 'CHECKLIST', label: 'Checklist progress', icon: '&#xE9D5;', kind: 'progress' },
    { code: 'CHECKLIST_ITEMS', label: 'Checklist items', icon: '&#xE9D5;', kind: 'progress' },
    { code: 'UPDATED', label: 'Updated', icon: '&#xE787;', kind: 'date-time' }
  ]
  const taskExportSortModes = {
    currentTaskOrder: 'CURRENT_TASK_ORDER',
    recipe: 'RECIPE'
  }
  // Presets select existing inventory fields; they never include bodies or files.
  const taskExportPresets = {
    brief: ['TITLE', 'LIST', 'STATUS', 'DEADLINE'],
    support: ['ID', 'TITLE', 'LIST', 'STATUS', 'PRIORITY', 'WAITING_FOR', 'OWNER', 'RESPONSIBLE', 'DEADLINE', 'CHECKLIST', 'UPDATED'],
    full: taskExportColumns.map(function (column) { return column.code })
  }
  const lookupSettingsGroups = {
    taskTypes: 'Task types',
    taskPriorities: 'Priorities',
    taskStatuses: 'Statuses'
  }
  const lookupSettingsGroupNouns = {
    taskTypes: 'task type',
    taskPriorities: 'priority',
    taskStatuses: 'status'
  }
  const lookupSettingsGroupDescriptions = {
    taskTypes: 'Add, edit, or remove task types.',
    taskPriorities: 'Add, edit, or remove priorities.',
    taskStatuses: 'Add, edit, or remove statuses.'
  }
  const preferenceSectionLabels = {
    general: 'General',
    appearance: 'Appearance',
    'task-details': 'Task details',
    'data-values': 'Data & values',
    database: 'Data & maintenance',
    'sample-data': 'Sample data'
  }
  const supportedEditorImageTypes = ['image/png', 'image/jpeg', 'image/gif', 'image/webp']
  const maxEditorImageBytes = 5 * 1024 * 1024
  const taskTransitionRevealDurationMs = 4200
  const wideLayoutMediaQuery = window.matchMedia('(min-width: 901px)')
  const defaultEditorHeight = 360
  const minimumEditorHeight = 200
  const maximumEditorHeight = 1800
  const editorHeightStep = 40
  const defaultTaskListWidth = 410
  const defaultUpcomingDeadlineDays = 14
  const minimumUpcomingDeadlineDays = 0
  const maximumUpcomingDeadlineDays = 365
  const layoutModeCodes = {
    auto: 'AUTO',
    sideBySide: 'SIDE_BY_SIDE',
    stacked: 'STACKED'
  }
  const taskFilterLayoutCodes = {
    compact: 'COMPACT',
    expanded: 'EXPANDED'
  }
  const unsavedChangesActionCodes = {
    ask: 'ASK',
    save: 'SAVE'
  }
  const finishedTaskNavigationCodes = {
    stayWithUndo: 'STAY_WITH_UNDO',
    switchToView: 'SWITCH_TO_VIEW'
  }
  const colorSchemeCodes = {
    light: 'LIGHT',
    dark: 'DARK'
  }
  const fontSizeCodes = {
    smallest: 'SMALLEST',
    small: 'SMALL',
    standard: 'STANDARD',
    large: 'LARGE',
    largest: 'LARGEST'
  }
  const fontSizePixelsByCode = {
    SMALLEST: 12,
    SMALL: 14,
    STANDARD: 16,
    LARGE: 18,
    LARGEST: 20
  }
  const colorSchemeStorageKey = 'okf-todo-color-scheme'
  const allTaskListsScope = 'ALL'
  const helpTopics = {
    'using-okf-todo': '/help/using-okf-todo.md',
    'okf-layer': '/help/okf-layer.md',
    'mcp-server': '/help/mcp-server.md'
  }

  let lookups = null
  let taskLists = []
  let activeTaskListId = null
  const taskListPositions = new Map()
  let previousTaskListScope = null
  let switchingTaskList = false
  let selectedTaskListManagerId = null
  let isTaskListManagerCreating = false
  let tasks = []
  let currentTask = null
  let currentTimelineItems = []
  let currentRelationshipCount = 0
  let revealedTaskDetails = false
  let currentView = 'active'
  let taskSortModes = createDefaultTaskSortModes()
  let taskSortDirections = createDefaultTaskSortDirections()
  let isEditorReady = false
  let isDirty = false
  let cleanFieldSnapshot = null
  let cleanTaskSnapshot = null
  let preferredBodyFormatCode = 'HTML'
  let preferredMarkdownEditType = 'MARKDOWN'
  let preferredEditorHeight = defaultEditorHeight
  let lookupSettings = null
  let tagSettings = null
  let activeLookupSettingsGroup = 'taskTypes'
  let editingLookupCode = null
  let editingTagId = null
  let hasLoadedLayoutPreference = false
  let layoutPreference = {
    taskListWidth: defaultTaskListWidth,
    taskListHeight: null,
    layoutMode: layoutModeCodes.auto,
    taskFilterLayout: taskFilterLayoutCodes.compact,
    unsavedChangesAction: unsavedChangesActionCodes.ask,
    finishedTaskNavigation: finishedTaskNavigationCodes.stayWithUndo,
    upcomingDeadlineDays: defaultUpcomingDeadlineDays,
    showSourceFields: false,
    showOwner: false,
    showResponsible: false,
    showRelationships: false,
    allowEditingCompletedTasks: false,
    allowEditingCancelledTasks: false,
    taskSelectionCoachmarkSeen: false,
    taskListScope: null,
    taskSortModes: taskSortModes,
    taskSortDirections: taskSortDirections,
    fontSize: fontSizeCodes.standard,
    colorScheme: document.documentElement.classList.contains('theme-dark')
      ? colorSchemeCodes.dark
      : colorSchemeCodes.light
  }
  const taskDetailPreferenceByControlId = {
    'show-source-fields': 'showSourceFields',
    'show-owner': 'showOwner',
    'show-responsible': 'showResponsible',
    'show-relationships': 'showRelationships',
    'allow-editing-completed-tasks': 'allowEditingCompletedTasks',
    'allow-editing-cancelled-tasks': 'allowEditingCancelledTasks'
  }
  let layoutPreferenceSaveTimer = null
  let editorHeightPreferenceSaveTimer = null
  let editorHeightDragState = null
  let unsavedChangesDialogResolve = null
  let completeWaitDialogResolve = null
  let confirmationDialogResolve = null
  let dirtyTrackingSuppressions = 0
  let taskEditorLoadsInProgress = 0
  let taskEditorLoadGeneration = 0
  const detailRequests = { relationships: 0, checklist: 0, attachments: 0, timeline: 0, comments: 0 }
  let detailSaveGeneration = 0
  let addingComment = false
  let addingAttachment = false
  let taskSelectionGeneration = 0
  let taskListLoadGeneration = 0
  let searchFocusGeneration = 0
  let commentDraftRevision = 0
  let appActivitiesInProgress = 0
  let appIdleTimer = null
  let activeHelpTopic = 'using-okf-todo'
  let activePreferenceSection = 'general'
  let databaseStatus = {
    totalTaskCount: 0,
    sampleTaskCount: 0,
    trashTaskCount: 0,
    attachmentCount: 0,
    commentCount: 0,
    checklistItemCount: 0,
    relationshipCount: 0,
    taskListCount: 0
  }
  let hasLoadedDatabaseStatus = false
  let hasSkippedFirstRunPrompt = false
  let pendingDatabaseResetMode = null
  let taskTransitionReveal = null
  let taskTransitionRevealTimer = null
  let isTaskSelectionMode = false
  let starredFinishedExpanded = false
  let activeTaskActionMenuId = null
  let activeTaskActionMenuAnchor = null
  let activeTaskActionMenuReturnFocus = null
  let lastTrashedTaskIds = []
  let lastTaskListMove = null
  let lastLifecycleUndo = null
  let pendingTaskListMoveIds = []
  let taskExportTaskListId = null
  let taskExportTaskIds = []
  let taskExportSelectedColumns = taskExportColumns.map(function (column) { return column.code })
  let taskExportSortMode = taskExportSortModes.currentTaskOrder
  let taskExportSortDirections = taskExportColumns.reduce(function (directions, column) {
    directions[column.code] = column.code === 'UPDATED' ? 'DESC' : 'ASC'
    return directions
  }, {})
  let taskExportDraggedColumn = null
  let taskExportColumnSavePromise = Promise.resolve()
  let taskExportChecklistItemsByTaskId = new Map()
  let taskExportChecklistPreviewPromise = null
  const taskExportExpandedChecklistTaskIds = new Set()
  let trashUndoTimer = null
  const selectedTaskIds = new Set()
  const helpDocumentCache = new Map()
  let helpRuntimeContextPromise = null

  function createMessageId() {
    if (window.crypto && window.crypto.randomUUID) {
      return window.crypto.randomUUID()
    }

    return `${Date.now()}-${Math.random().toString(16).slice(2)}`
  }

  function sendNativeMessage(message) {
    const serializedMessage = JSON.stringify(message)

    if (window.external && typeof window.external.sendMessage === 'function') {
      window.external.sendMessage(serializedMessage)
      return
    }

    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage(serializedMessage)
      return
    }

    throw new Error('Photino message bridge is unavailable.')
  }

  // <body data-app-idle="true"> means that no bridge request, task load, list reload, save
  // or lifecycle action is in flight. UI tests wait for it after each action. A modal that
  // is waiting for the user counts as idle.
  // The attribute is set one timer tick after the last activity ends, so work that
  // continues in promise callbacks never looks idle, and timers queued while finishing
  // (such as the end of dirty-tracking suppression) have run first.
  function beginAppActivity() {
    appActivitiesInProgress += 1
    window.clearTimeout(appIdleTimer)
    appIdleTimer = null
    document.body.removeAttribute('data-app-idle')

    let hasEnded = false
    return function endAppActivity() {
      if (hasEnded) {
        return
      }

      hasEnded = true
      appActivitiesInProgress = Math.max(0, appActivitiesInProgress - 1)
      if (appActivitiesInProgress > 0) {
        return
      }

      window.clearTimeout(appIdleTimer)
      appIdleTimer = window.setTimeout(function () {
        appIdleTimer = null
        if (appActivitiesInProgress === 0) {
          document.body.setAttribute('data-app-idle', 'true')
        }
      }, 0)
    }
  }

  async function trackAppActivity(work) {
    const endAppActivity = beginAppActivity()
    try {
      return await work()
    } finally {
      endAppActivity()
    }
  }

  function sendBridgeMessage(type, payload) {
    return trackAppActivity(function () {
      return sendBridgeMessageNow(type, payload)
    })
  }

  function sendBridgeMessageNow(type, payload) {
    const messageId = createMessageId()
    const timeoutMs = type === 'database.backup.create'
      || type === 'database.restore.prepare'
      || type === 'database.reset.prepare'
      || type === 'database.sample.create'
      || type === 'database.sample.remove'
      ? null
      : type === 'image.create' || type === 'image.get'
        ? imageBridgeTimeoutMs
        : bridgeTimeoutMs

    return new Promise(function (resolve, reject) {
      const timeoutId = timeoutMs === null
        ? null
        : window.setTimeout(function () {
            pendingRequests.delete(messageId)
            reject(new Error(`Timed out waiting for ${type}.`))
          }, timeoutMs)

      pendingRequests.set(messageId, {
        resolve: function (value) {
          if (timeoutId !== null) {
            window.clearTimeout(timeoutId)
          }
          resolve(value)
        },
        reject: function (error) {
          if (timeoutId !== null) {
            window.clearTimeout(timeoutId)
          }
          reject(error)
        }
      })

      try {
        sendNativeMessage({
          messageId,
          type,
          payload
        })
      } catch (error) {
        pendingRequests.delete(messageId)
        if (timeoutId !== null) {
          window.clearTimeout(timeoutId)
        }
        reject(error)
      }
    })
  }

  function receiveBridgeMessage(message) {
    let response

    try {
      response = typeof message === 'string' ? JSON.parse(message) : message
    } catch {
      return
    }

    const pendingRequest = pendingRequests.get(response.messageId)
    if (!pendingRequest) {
      return
    }

    pendingRequests.delete(response.messageId)

    if (response.ok) {
      pendingRequest.resolve(response.payload)
      return
    }

    pendingRequest.reject(response.error || {
      code: 'UnexpectedError',
      message: 'Unexpected bridge error.'
    })
  }

  function initializeBridgeReceiver() {
    try {
      if (window.external && typeof window.external.receiveMessage === 'function') {
        window.external.receiveMessage(receiveBridgeMessage)
      }
    } catch (error) {
      setStatus(error.message || 'Could not register Photino bridge receiver', 'error')
    }

    try {
      if (window.chrome && window.chrome.webview) {
        window.chrome.webview.addEventListener('message', function (event) {
          receiveBridgeMessage(event.data)
        })
      }
    } catch (error) {
      setStatus(error.message || 'Could not register WebView bridge receiver', 'error')
    }
  }

  function encodeText(value) {
    return String(value || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
  }

  function encodeAttribute(value) {
    return encodeText(value).replace(/"/g, '&quot;')
  }

  function normalizeBadgeColor(value) {
    const color = String(value || '').trim()
    return /^#[0-9a-fA-F]{6}$/.test(color) ? color : null
  }

  function getColorInputValue(value, fallback) {
    return normalizeBadgeColor(value) || fallback
  }

  function renderBadge(label, backgroundColor, foregroundColor) {
    const safeBackground = normalizeBadgeColor(backgroundColor)
    const safeForeground = normalizeBadgeColor(foregroundColor)
    const style = safeBackground && safeForeground
      ? ` style="background-color: ${safeBackground}; color: ${safeForeground};"`
      : ''

    return `<span class="task-badge"${style}>${encodeText(label)}</span>`
  }

  function renderTaskStatusBadge(task) {
    if (task.taskStatusCode === 'ACTIVE') {
      return renderBadge(task.taskStatusName, task.taskStatusBackgroundColor, task.taskStatusForegroundColor)
    }

    const marker = task.taskStatusCode === 'COMPLETED' ? '✓ ' : task.taskStatusCode === 'CANCELLED' ? '✕ ' : ''
    return renderBadge(marker + task.taskStatusName, task.taskStatusBackgroundColor, task.taskStatusForegroundColor)
  }

  function formatDate(value) {
    if (!value) {
      return ''
    }

    return String(value).slice(0, 10)
  }

  function getLocalTodayDateKey() {
    const today = new Date()
    const month = String(today.getMonth() + 1).padStart(2, '0')
    const day = String(today.getDate()).padStart(2, '0')
    return `${today.getFullYear()}-${month}-${day}`
  }

  function getLocalDateKeyOffset(daysOffset) {
    const date = new Date()
    date.setHours(12, 0, 0, 0)
    date.setDate(date.getDate() + daysOffset)
    const month = String(date.getMonth() + 1).padStart(2, '0')
    const day = String(date.getDate()).padStart(2, '0')
    return `${date.getFullYear()}-${month}-${day}`
  }

  function normalizeUpcomingDeadlineDays(value) {
    if (value === null || value === undefined || String(value).trim() === '') {
      return defaultUpcomingDeadlineDays
    }

    const parsed = Number(value)
    if (!Number.isFinite(parsed)) {
      return defaultUpcomingDeadlineDays
    }

    return Math.min(
      maximumUpcomingDeadlineDays,
      Math.max(minimumUpcomingDeadlineDays, Math.round(parsed)))
  }

  function isTaskOverdue(task) {
    const deadline = formatDate(task && task.deadline)
    return task
      && !task.deletedAt
      && task.taskStatusCode === 'ACTIVE'
      && /^\d{4}-\d{2}-\d{2}$/.test(deadline)
      && deadline < getLocalTodayDateKey()
  }

  function isTaskDueSoon(task) {
    const deadline = formatDate(task && task.deadline)
    const upcomingDays = normalizeUpcomingDeadlineDays(layoutPreference.upcomingDeadlineDays)
    if (!task
      || task.deletedAt
      || task.taskStatusCode !== 'ACTIVE'
      || upcomingDays <= 0
      || !/^\d{4}-\d{2}-\d{2}$/.test(deadline)) {
      return false
    }

    const todayKey = getLocalTodayDateKey()
    return deadline >= todayKey && deadline < getLocalDateKeyOffset(upcomingDays)
  }

  function formatShortDate(value) {
    const formatted = formatDate(value)
    return formatted || ''
  }

  function formatDateTime(value) {
    if (!value) {
      return ''
    }

    const date = new Date(value)
    if (Number.isNaN(date.getTime())) {
      return String(value)
    }

    return date.toLocaleString()
  }

  function setStatus(message, state) {
    $('#save-status')
      .removeClass('is-ready is-dirty is-saved is-error')
      .addClass(state ? `is-${state}` : '')
      .attr('title', message)
      .text(message)
  }

  function getErrorMessage(error, fallback) {
    return error && error.message ? error.message : fallback
  }

  function getHelpRuntimeContext() {
    if (!helpRuntimeContextPromise) {
      helpRuntimeContextPromise = sendBridgeMessage('help.runtimeContext.get', {})
        .catch(function (error) {
          helpRuntimeContextPromise = null
          throw error
        })
    }

    return helpRuntimeContextPromise
  }

  async function prepareHelpMarkdown(topic, markdown) {
    if (topic !== 'okf-layer' && topic !== 'mcp-server') {
      return markdown
    }

    const context = await getHelpRuntimeContext()
    return markdown
      .split('{{OKF_TODO_OPERATING_SYSTEM}}').join(context.operatingSystem)
      .split('{{OKF_TODO_OKF_ENTRY_PATH}}').join(context.okfEntryPath)
      .split('{{OKF_TODO_DATABASE_PATH}}').join(context.databasePath)
      .split('{{OKF_TODO_MCP_CONFIG_PATH}}').join(context.mcpConfigPath)
      .split('{{OKF_TODO_MCP_CONFIG_JSON}}').join(context.mcpConfigJson)
      .split('{{OKF_TODO_MCP_LAUNCH_DESCRIPTION}}').join(context.mcpLaunchDescription)
  }

  async function copyTextToClipboard(text) {
    if (navigator.clipboard && typeof navigator.clipboard.writeText === 'function') {
      await navigator.clipboard.writeText(text)
      return
    }

    const textArea = document.createElement('textarea')
    textArea.value = text
    textArea.setAttribute('readonly', '')
    textArea.style.position = 'fixed'
    textArea.style.opacity = '0'
    document.body.appendChild(textArea)
    textArea.select()

    try {
      if (!document.execCommand('copy')) {
        throw new Error('The clipboard rejected the copy operation.')
      }
    } finally {
      textArea.remove()
    }
  }

  function getViewForTask(task) {
    if (task && task.deletedAt) {
      return 'trash'
    }

    const statusCode = task && task.taskStatusCode

    if (statusCode === 'COMPLETED') {
      return 'completed'
    }

    if (statusCode === 'CANCELLED') {
      return 'all'
    }

    return 'active'
  }

  function hasActiveWaitingTarget(task) {
    const label = task && task.activeWaitingForLabel != null
      ? task.activeWaitingForLabel
      : task && task.activeWaitingFor
        ? task.activeWaitingFor.label
        : null
    return Boolean((label || '').toString().trim())
  }

  function selectViewForTask(task) {
    currentView = getViewForTask(task)
  }

  function getLifecycleTransitionPresentation(task) {
    const view = getViewForTask(task)
    const viewLabel = viewLabels[view]
    const statusLabel = task && task.taskStatusName
      ? task.taskStatusName.toString().trim()
      : viewLabel
    const kind = task && task.taskStatusCode === 'CANCELLED'
      ? 'cancelled'
      : task && task.taskStatusCode === 'COMPLETED'
        ? 'completed'
        : 'active'
    const icon = kind === 'cancelled'
      ? '&#xE711;'
      : kind === 'completed'
        ? '&#xE73E;'
        : '&#xE72C;'

    return {
      taskId: Number(task.id),
      view,
      kind,
      icon,
      rowLabel: 'Just moved',
      headerLabel: `${statusLabel.toUpperCase()} · VIEWING IN ${viewLabel.toUpperCase()}`
    }
  }

  function getTaskTransitionReveal(task) {
    if (!taskTransitionReveal || !task || Number(task.id) !== taskTransitionReveal.taskId) {
      return null
    }

    return taskTransitionReveal
  }

  function clearTaskTransitionReveal(shouldRender) {
    if (taskTransitionRevealTimer !== null) {
      window.clearTimeout(taskTransitionRevealTimer)
      taskTransitionRevealTimer = null
    }

    if (!taskTransitionReveal) {
      return
    }

    taskTransitionReveal = null

    if (shouldRender !== false) {
      if (currentTask) {
        renderTaskHeaderAndActions(currentTask)
      }
      renderTaskList()
    }
  }

  function beginTaskTransitionReveal(task) {
    clearTaskTransitionReveal(false)
    taskTransitionReveal = getLifecycleTransitionPresentation(task)
    return taskTransitionReveal
  }

  function scheduleTaskTransitionRevealClear() {
    if (!taskTransitionReveal) {
      return
    }

    const revealTaskId = taskTransitionReveal.taskId
    taskTransitionRevealTimer = window.setTimeout(function () {
      if (!taskTransitionReveal || taskTransitionReveal.taskId !== revealTaskId) {
        return
      }

      clearTaskTransitionReveal(true)
    }, taskTransitionRevealDurationMs)
  }

  function readBlobAsDataUrl(blob) {
    return new Promise(function (resolve, reject) {
      const reader = new FileReader()

      reader.onload = function () {
        resolve(reader.result)
      }

      reader.onerror = function () {
        reject(new Error('Could not read selected image.'))
      }

      reader.readAsDataURL(blob)
    })
  }

  async function readBlobAsBase64(blob) {
    const dataUrl = await readBlobAsDataUrl(blob)
    const markerIndex = String(dataUrl).indexOf(',')

    if (markerIndex < 0) {
      throw new Error('Could not read selected image.')
    }

    return String(dataUrl).slice(markerIndex + 1)
  }

  function chooseEditorImageFile() {
    return new Promise(function (resolve) {
      const input = document.createElement('input')
      input.type = 'file'
      input.accept = supportedEditorImageTypes.join(',')
      input.style.position = 'fixed'
      input.style.left = '-10000px'
      input.style.width = '1px'
      input.style.height = '1px'

      input.addEventListener('change', function () {
        const file = input.files && input.files.length > 0 ? input.files[0] : null
        input.remove()
        resolve(file)
      })

      document.body.appendChild(input)
      input.click()
    })
  }

  async function pickEditorImage(blob) {
    if (!currentTask || !currentTask.id) {
      setStatus('Save the task before adding images', 'error')
      return null
    }
    if (!canMutateCurrentTask()) {
      return null
    }

    const imageBlob = blob || await chooseEditorImageFile()

    if (!imageBlob) {
      return null
    }

    if (!supportedEditorImageTypes.includes(imageBlob.type)) {
      setStatus('Select a PNG, JPEG, GIF, or WebP image', 'error')
      return null
    }

    if (imageBlob.size > maxEditorImageBytes) {
      setStatus('Image must be 5 MB or smaller', 'error')
      return null
    }

    const image = await sendBridgeMessage('image.create', {
      taskId: currentTask.id,
      issueId: null,
      filename: imageBlob.name || null,
      mimeType: imageBlob.type,
      base64Data: await readBlobAsBase64(imageBlob),
      width: null,
      height: null
    })

    return {
      src: image.src,
      attributes: {
        alt: imageBlob.name || 'image'
      }
    }
  }

  function getEditorDisplayBody(body) {
    return body || ''
  }

  function getPersistedEditorBody() {
    const modeCode = $('#editor-mode').val().toString()
    const body = modeCode === 'MARKDOWN'
      ? window.Editor.getMarkdown()
      : window.Editor.getHtml()

    if (modeCode === 'MARKDOWN' || !body) {
      return body
    }

    const template = document.createElement('template')
    template.innerHTML = body
    template.content.querySelectorAll('img').forEach(function (image) {
      const stableSrc = image.getAttribute('data-app-src')
      if (!stableSrc) {
        return
      }

      image.setAttribute('src', stableSrc)
      image.removeAttribute('data-app-src')
    })

    return template.innerHTML
  }

  function setFieldInvalid(selector, isInvalid) {
    $(selector).toggleClass('is-invalid', isInvalid)
  }

  function clearValidationState() {
    $('#task-title, #task-list-owner, #task-type, #waiting-text').removeClass('is-invalid')
  }

  function suppressDirtyTracking() {
    dirtyTrackingSuppressions += 1

    return function () {
      window.setTimeout(function () {
        dirtyTrackingSuppressions = Math.max(0, dirtyTrackingSuppressions - 1)
      }, 0)
    }
  }

  function normalizeSnapshotValue(value) {
    return value == null ? '' : String(value)
  }

  function normalizeSnapshotTags(values) {
    return (values || [])
      .map(function (value) { return String(value).trim() })
      .filter(Boolean)
      .sort(function (left, right) { return left.localeCompare(right, undefined, { sensitivity: 'base' }) })
  }

  function createCurrentFieldSnapshot() {
    if (!currentTask) {
      return null
    }

    return {
      title: normalizeSnapshotValue($('#task-title').val().toString().trim()),
      taskListId: normalizeSnapshotValue(Number($('#task-list-owner').val()) || null),
      taskTypeCode: normalizeSnapshotValue($('#task-type').val().toString()),
      taskPriorityCode: normalizeSnapshotValue($('#task-priority').val().toString() || null),
      taskSourceCode: normalizeSnapshotValue($('#task-source').val().toString() || null),
      sourceReference: normalizeSnapshotValue($('#task-source-reference').val().toString().trim() || null),
      sourceUrl: normalizeSnapshotValue($('#task-source-url').val().toString().trim() || null),
      owner: normalizeSnapshotValue($('#task-owner').val().toString().trim() || null),
      responsible: normalizeSnapshotValue($('#task-responsible').val().toString().trim() || null),
      deadline: normalizeSnapshotValue($('#task-deadline').val().toString() || null),
      activeWaitingForLabel: normalizeSnapshotValue($('#waiting-text').val().toString().trim() || null),
      tags: normalizeSnapshotTags($('#task-tags').val() || [])
    }
  }

  function buildTaskSnapshot(fields, body, bodyFormatCode) {
    return {
      title: fields.title,
      taskListId: fields.taskListId,
      taskTypeCode: fields.taskTypeCode,
      body: normalizeSnapshotValue(body),
      bodyFormatCode: normalizeSnapshotValue(bodyFormatCode),
      taskPriorityCode: fields.taskPriorityCode,
      taskSourceCode: fields.taskSourceCode,
      sourceReference: fields.sourceReference,
      sourceUrl: fields.sourceUrl,
      owner: fields.owner,
      responsible: fields.responsible,
      deadline: fields.deadline,
      activeWaitingForLabel: fields.activeWaitingForLabel,
      tags: fields.tags
    }
  }

  function createCurrentTaskSnapshot() {
    if (!currentTask || !isEditorReady) {
      return null
    }

    const fields = createCurrentFieldSnapshot()
    if (!fields) {
      return null
    }

    const payload = getTaskPayload()
    return buildTaskSnapshot(fields, payload.body, payload.bodyFormatCode)
  }

  function snapshotsMatch(left, right) {
    return JSON.stringify(left) === JSON.stringify(right)
  }

  function setCleanTaskSnapshot() {
    cleanFieldSnapshot = createCurrentFieldSnapshot()
    cleanTaskSnapshot = createCurrentTaskSnapshot()
  }

  function markDirty() {
    if (!currentTask
      || !isTaskEditable(currentTask)
      || dirtyTrackingSuppressions > 0) {
      return
    }

    if (!isEditorReady) {
      const currentFields = createCurrentFieldSnapshot()
      if (cleanFieldSnapshot && currentFields && snapshotsMatch(cleanFieldSnapshot, currentFields)) {
        isDirty = false
        setStatus(currentTask.id ? 'Loaded' : 'Draft', 'ready')
        return
      }

      clearValidationState()
      isDirty = true
      setStatus('Unsaved changes', 'dirty')
      return
    }

    const currentSnapshot = createCurrentTaskSnapshot()
    if (cleanTaskSnapshot && currentSnapshot && snapshotsMatch(cleanTaskSnapshot, currentSnapshot)) {
      isDirty = false
      setStatus(currentTask && currentTask.id ? 'Loaded' : 'Draft', 'ready')
      return
    }

    clearValidationState()
    isDirty = true
    setStatus('Unsaved changes', 'dirty')
  }

  function hasUnsavedChanges() {
    if (!currentTask || !isTaskEditable(currentTask)) {
      return false
    }

    if (!isEditorReady) {
      const currentFields = createCurrentFieldSnapshot()
      if (!cleanFieldSnapshot || !currentFields) {
        return isDirty
      }

      isDirty = !snapshotsMatch(cleanFieldSnapshot, currentFields)
      if (isDirty) {
        clearValidationState()
        setStatus('Unsaved changes', 'dirty')
      }

      return isDirty
    }

    const currentSnapshot = createCurrentTaskSnapshot()
    if (!cleanTaskSnapshot || !currentSnapshot) {
      return isDirty
    }

    isDirty = !snapshotsMatch(cleanTaskSnapshot, currentSnapshot)
    if (isDirty) {
      clearValidationState()
      setStatus('Unsaved changes', 'dirty')
    }

    return isDirty
  }

  function resolveUnsavedChangesDialog(choice) {
    if (!unsavedChangesDialogResolve) {
      return
    }

    const resolve = unsavedChangesDialogResolve
    unsavedChangesDialogResolve = null
    resolve(choice)
  }

  function setUnsavedChangesDialogBusy(isBusy) {
    $('#unsaved-save-button')
      .prop('disabled', isBusy)
      .text(isBusy ? 'Saving' : 'Save')
    $('#unsaved-discard-button, #unsaved-cancel-button').prop('disabled', isBusy)
  }

  function closeUnsavedChangesDialog() {
    setUnsavedChangesDialogBusy(false)
    $('#unsaved-changes-overlay').prop('hidden', true)
  }

  function showUnsavedChangesDialog(message) {
    return new Promise(function (resolve) {
      unsavedChangesDialogResolve = resolve
      $('#unsaved-changes-message').text(message || 'Save your changes before switching context?')
      setUnsavedChangesDialogBusy(false)
      $('#unsaved-changes-overlay').prop('hidden', false)
      $('#unsaved-save-button').trigger('focus')
    })
  }

  async function allowContextSwitch() {
    if (!hasUnsavedChanges()) {
      return true
    }

    if (layoutPreference.unsavedChangesAction === unsavedChangesActionCodes.save) {
      try {
        return Boolean(await saveTask())
      } catch (error) {
        setStatus(getErrorMessage(error, 'Could not save task'), 'error')
        return false
      }
    }

    const choice = await showUnsavedChangesDialog()
    if (choice === 'cancel') {
      closeUnsavedChangesDialog()
      return false
    }

    if (choice === 'discard') {
      closeUnsavedChangesDialog()
      isDirty = false
      setStatus('Changes discarded', 'ready')
      return true
    }

    try {
      setUnsavedChangesDialogBusy(true)
      const saved = await saveTask()
      if (saved) {
        closeUnsavedChangesDialog()
        return true
      }

      closeUnsavedChangesDialog()
      return false
    } catch (error) {
      closeUnsavedChangesDialog()
      setStatus(getErrorMessage(error, 'Could not save task'), 'error')
      return false
    }
  }

  function resolveCompleteWaitDialog(choice) {
    if (!completeWaitDialogResolve) {
      return
    }

    const resolve = completeWaitDialogResolve
    completeWaitDialogResolve = null
    resolve(choice)
  }

  function closeCompleteWaitDialog() {
    $('#complete-wait-overlay').prop('hidden', true)
  }

  function showCompleteWaitDialog(waitingLabel) {
    return new Promise(function (resolve) {
      completeWaitDialogResolve = resolve
      $('#complete-wait-target').text(waitingLabel)
      $('#complete-wait-overlay').prop('hidden', false)
      $('#complete-wait-clear-button').trigger('focus')
    })
  }

  function renderTaskSortOptions() {
    return taskSortGroups.map(function (group) {
      const options = group.options.map(function (option) {
        return `<option value="${option.code}">${option.label}</option>`
      }).join('')
      return `<optgroup label="${group.label}">${options}</optgroup>`
    }).join('')
  }

  function renderTaskViewOptions() {
    return Object.keys(viewLabels).map(function (view) {
      return `<option value="${view}">${viewLabels[view]}</option>`
    }).join('')
  }

  function renderTaskViewRail() {
    const viewIcons = {
      active: '&#xE80F;',
      ready: '&#xE768;',
      starred: '&#xE734;',
      attention: '&#xE814;',
      actnow: '&#xE7C1;',
      waiting: '&#xE823;',
      completed: '&#xE73E;',
      all: '&#xEA37;',
      trash: '&#xE74D;'
    }

    return Object.keys(viewLabels).map(function (view) {
      return `
        <button class="task-view-rail-button" type="button" data-task-view="${view}" aria-label="${viewLabels[view]}: ${viewDescriptions[view]}" title="${viewDescriptions[view]}">
          <span class="fluent-icon" aria-hidden="true">${viewIcons[view]}</span>
          <span class="task-view-rail-label">${viewLabels[view]}</span>
        </button>
      `
    }).join('')
  }

  function getTaskSortOption(code) {
    return taskSortOptions.find(function (option) {
      return option.code === code
    }) || taskSortOptions[0]
  }

  function createDefaultTaskSortModes() {
    return Object.keys(viewLabels).reduce(function (modes, view) {
      modes[view] = view === 'trash' ? 'RECENTLY_UPDATED' : defaultTaskSortMode
      return modes
    }, {})
  }

  function createDefaultTaskSortDirections() {
    return Object.keys(viewLabels).reduce(function (directions, view) {
      directions[view] = view === 'trash'
        ? taskSortDirectionCodes.descending
        : defaultTaskSortDirection
      return directions
    }, {})
  }

  function getCanonicalTaskSortMode(value) {
    const normalized = String(value || defaultTaskSortMode).trim().toUpperCase()
    return legacyTaskSortModes[normalized] || normalized
  }

  function inferLegacyTaskSortDirection(value) {
    const normalized = String(value || defaultTaskSortMode).trim().toUpperCase()
    return normalized === 'RECENTLY_UPDATED'
      || normalized === 'NEWEST_CREATED'
      || normalized === 'TITLE_DESC'
      ? taskSortDirectionCodes.descending
      : taskSortDirectionCodes.ascending
  }

  function normalizeTaskSortModes(values) {
    const normalized = createDefaultTaskSortModes()
    Object.keys(normalized).forEach(function (view) {
      const candidate = values && typeof values[view] === 'string'
        ? getCanonicalTaskSortMode(values[view])
        : defaultTaskSortMode
      normalized[view] = getTaskSortOption(candidate).code
    })
    return normalized
  }

  function normalizeTaskSortDirections(values, rawModes) {
    const normalized = createDefaultTaskSortDirections()
    Object.keys(normalized).forEach(function (view) {
      const candidate = values && typeof values[view] === 'string'
        ? values[view].trim().toUpperCase()
        : inferLegacyTaskSortDirection(rawModes && rawModes[view])
      normalized[view] = candidate === taskSortDirectionCodes.descending
        ? taskSortDirectionCodes.descending
        : taskSortDirectionCodes.ascending
    })
    return normalized
  }

  function getCurrentTaskSortMode() {
    return taskSortModes[currentView] || defaultTaskSortMode
  }

  function getCurrentTaskSortDirection() {
    return taskSortDirections[currentView] || defaultTaskSortDirection
  }

  function syncTaskSortControl() {
    const option = getTaskSortOption(getCurrentTaskSortMode())
    const direction = getCurrentTaskSortDirection()
    const directionLabel = direction === taskSortDirectionCodes.descending
      ? 'Descending'
      : 'Ascending'
    $('#task-sort').val(option.code)
    $('#task-sort-direction')
      .html(
        `<span class="fluent-icon" aria-hidden="true">${
          direction === taskSortDirectionCodes.descending ? '&#xE74B;' : '&#xE74A;'
        }</span>`)
      .attr('aria-label', `Sort ${directionLabel.toLowerCase()}`)
      .attr('title', `Sort ${directionLabel.toLowerCase()}`)
    const directionDescription = direction === taskSortDirectionCodes.descending
      ? 'Descending reverses this order.'
      : 'Ascending uses this order.'
    const description = `${option.description} ${directionDescription}`
    $('#task-sort-description').text(description)
    $('#task-sort-help')
      .attr('title', description)
      .attr('aria-label', `${option.label}: ${description}`)
  }

  function renderShell() {
    const keyboardIcon = `<svg class="keyboard-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor"
        stroke-width="1.7" stroke-linecap="round" aria-hidden="true">
      <rect x="1.5" y="5" width="21" height="14" rx="2.5"></rect>
      <path d="M5 9h.25 M8.5 9h.25 M12 9h.25 M15.5 9h.25 M19 9h.25 M5 12h.25 M8.5 12h.25 M12 12h.25 M15.5 12h.25 M19 12h.25 M8 15.3h8"></path>
    </svg>`
    $('#app').html(`
      <main class="app-shell">
        <header class="app-topbar">
          <div class="app-brand">
            <div class="app-brand-copy">
              <h1 id="app-title">OKF Todo</h1>
              <span class="app-brand-tagline">Local task system</span>
              <nav class="app-brand-links" aria-label="Project links">
                <a class="app-brand-link" href="https://github.com/dalby-md/OKF-Todo" target="_blank" rel="noopener noreferrer">GitHub</a>
                <a class="app-brand-link" href="https://dalby.md" target="_blank" rel="noopener noreferrer">dalby.md</a>
              </nav>
            </div>
          </div>
          <div class="task-list-switcher-group" aria-label="Task list">
            <label class="task-list-switcher-field" for="task-list-switcher">
              <span class="task-list-switcher-label">List</span>
              <span class="task-list-switcher-control">
                <span class="task-list-switcher-icon fluent-icon" aria-hidden="true">&#xE8FD;</span>
                <select id="task-list-switcher" aria-label="Active task list"></select>
              </span>
            </label>
            <button type="button" id="list-picker-button" aria-label="Switch lists" aria-haspopup="dialog"
              aria-keyshortcuts="F5 Control+Tab" title="Switch lists (F5) · Previous list (Ctrl+Tab)">F5</button>
            <span class="task-list-switcher-divider" aria-hidden="true"></span>
            <button id="manage-task-lists-button" class="secondary-button manage-task-lists-button" type="button" aria-label="Manage lists" title="Manage lists">
              <span class="fluent-icon" aria-hidden="true">&#xE713;</span>
              <span>Manage</span>
            </button>
          </div>
          <div class="app-actions" aria-label="Task actions">
            <span id="save-status" class="save-status is-ready" role="status">Ready</span>
            <button id="shortcuts-button" class="icon-button setup-button" type="button" aria-label="Keyboard shortcuts"
              aria-keyshortcuts="Shift+F1" aria-haspopup="dialog" title="Keyboard shortcuts (Shift+F1)">${keyboardIcon}</button>
            <button id="help-button" class="icon-button setup-button" type="button" aria-label="Help" aria-keyshortcuts="F1" title="Help (F1)">
              <span class="fluent-icon" aria-hidden="true">&#xE897;</span>
              <span>Help</span>
            </button>
            <button id="settings-button" class="icon-button setup-button" type="button" aria-label="Settings" title="Settings">
              <span class="fluent-icon" aria-hidden="true">&#xE713;</span>
              <span>Settings</span>
            </button>
            <span class="app-action-divider" aria-hidden="true"></span>
            <button id="new-task-button" type="button" aria-keyshortcuts="F2" title="New task (F2)">
              <span class="fluent-icon" aria-hidden="true">&#xE710;</span>
              <span>New task</span>
            </button>
            <button id="complete-button" class="secondary-button" type="button" aria-keyshortcuts="F9" title="Complete task (F9)" disabled>Complete</button>
            <button id="cancel-button" class="secondary-button danger-button" type="button" disabled>Cancel task</button>
            <span id="save-shortcut-tooltip" class="save-shortcut-tooltip" title="Save task (F8)">
              <button id="save-button" type="button" data-save-shortcut aria-label="Save task (F8)" aria-keyshortcuts="F8" disabled>Save</button>
            </span>
          </div>
        </header>

        <div class="workspace-shell">
          <nav class="task-view-rail" aria-label="Task views">
            <div class="task-view-rail-heading">
              <span class="fluent-icon" aria-hidden="true">&#xE8FD;</span>
              <span>Views</span>
            </div>
            ${renderTaskViewRail()}
          </nav>

          <aside class="task-sidebar" aria-labelledby="task-list-title">
            <header class="sidebar-header">
              <div class="task-sidebar-heading">
                <p class="eyebrow">Task queue</p>
                <div class="task-sidebar-title-line">
                  <h2 id="task-list-title">Active</h2>
                  <span id="task-list-view-help" class="task-list-view-help fluent-icon" tabindex="0" role="img" aria-label="About the Attention view" title="${viewDescriptions.attention}" hidden>&#xE946;</span>
                  <span id="task-list-header-count" class="task-list-header-count" aria-live="polite">0 tasks</span>
                </div>
              </div>
              <div class="sidebar-header-actions">
                <button id="task-export-button" class="secondary-button task-export-button" type="button">
                  <span class="fluent-icon" aria-hidden="true">&#xEDE1;</span>
                  <span>Export</span>
                </button>
                <button id="task-select-mode-button" class="secondary-button task-select-mode-button" type="button" aria-describedby="task-selection-coachmark" aria-keyshortcuts="F6" title="Select tasks (F6)" hidden>
                  <span class="fluent-icon task-select-mode-icon" aria-hidden="true">&#xE73A;</span>
                  <span class="task-select-mode-label">Select tasks</span>
                </button>
                <div id="task-selection-coachmark" class="task-selection-coachmark" role="note" aria-label="Task selection tip" hidden>
                  <button id="task-selection-coachmark-dismiss" class="task-selection-coachmark-dismiss" type="button" aria-label="Dismiss selection tip">&times;</button>
                  <strong>Select several tasks</strong>
                  <span>Choose Select tasks, mark the items you need, then use the action bar.</span>
                </div>
                <div class="task-view-header-menu">
                  <button id="task-view-overflow-button" class="secondary-button task-view-overflow-button" type="button" aria-label="More view actions" title="More view actions" aria-haspopup="menu" aria-controls="task-view-overflow-menu" aria-expanded="false" hidden>
                    <span class="task-view-overflow-label">More</span>
                    <span class="fluent-icon task-view-overflow-chevron" aria-hidden="true">&#xE70D;</span>
                    <span class="task-view-overflow-compact" aria-hidden="true">&hellip;</span>
                  </button>
                  <div id="task-view-overflow-menu" class="task-view-overflow-menu" role="menu" hidden>
                    <button id="task-view-move-cancelled" class="task-view-overflow-menu-item" type="button" role="menuitem" hidden>
                      <span class="fluent-icon" aria-hidden="true">&#xE711;</span>
                      <span>Move all cancelled to Trash</span>
                    </button>
                    <button id="trash-empty-button" class="task-view-overflow-menu-item is-danger" type="button" role="menuitem" hidden>
                      <span class="fluent-icon" aria-hidden="true">&#xE74D;</span>
                      <span>Empty Trash&hellip;</span>
                    </button>
                  </div>
                </div>
              </div>
            </header>

          <div class="task-browse-controls" aria-label="Browse tasks">
            <div class="task-browse-primary">
              <label class="task-view-field task-view-compact" for="task-view">
                <span class="sr-only">Task view</span>
                <select id="task-view" aria-label="Task view">
                  ${renderTaskViewOptions()}
                </select>
              </label>

              <label class="task-search-field" for="task-search">
                <span class="sr-only">Search tasks</span>
                <span class="task-search-icon fluent-icon" aria-hidden="true">&#xE721;</span>
                <input id="task-search" class="task-search" type="search" placeholder="Search tasks" autocomplete="off" aria-keyshortcuts="F3" title="Press ↓ to open the first match. Type #123 and press Enter to jump to a task across lists and views.">
                <kbd aria-hidden="true">F3</kbd>
              </label>
            </div>

            <div class="task-browse-secondary">
              <div class="task-filter-menu">
                <button id="task-filter-button" class="secondary-button task-filter-button" type="button" aria-expanded="false" aria-controls="task-filter-popover">
                  <span class="fluent-icon" aria-hidden="true">&#xE71C;</span>
                  <span>Filters</span>
                  <span id="task-filter-count-badge" class="task-filter-count-badge">0</span>
                </button>
                <div id="task-filter-popover" class="task-filter-popover" hidden>
                  <div class="task-filter-popover-header">
                    <strong>Filters</strong>
                    <span>Narrow the current view</span>
                  </div>
                  <div class="task-filter-popover-grid">
                    <label class="task-filter-popover-field" for="task-type-filter">
                      <span>Type</span>
                      <select id="task-type-filter" aria-label="Filter by task type">
                        <option value="">Any</option>
                      </select>
                    </label>

                    <label class="task-filter-popover-field" for="task-status-filter">
                      <span>Status</span>
                      <select id="task-status-filter" aria-label="Filter by task status">
                        <option value="">Any</option>
                      </select>
                    </label>

                    <label class="task-filter-popover-field" for="task-priority-filter">
                      <span>Priority</span>
                      <select id="task-priority-filter" aria-label="Filter by priority">
                        <option value="">Any</option>
                      </select>
                    </label>

                    <label class="task-filter-popover-field task-filter-popover-tags" for="task-tag-filter">
                      <span>Tags</span>
                      <select id="task-tag-filter" multiple aria-label="Filter tasks by tags"></select>
                      <small>Matches any selected tag.</small>
                    </label>
                  </div>
                </div>
              </div>

              <div class="task-sort-field">
                <label for="task-sort">Sort</label>
                <span id="task-sort-help" class="task-sort-help fluent-icon" tabindex="0" role="img" aria-label="About the selected sort order" title="Shows work in this order: overdue, urgent, ready active work, waiting, can wait, then finished. Within each group, earlier deadlines come first. Ascending uses this order.">&#xE946;</span>
                <select id="task-sort" aria-describedby="task-sort-description">
                  ${renderTaskSortOptions()}
                </select>
                <button id="task-sort-direction" class="task-sort-direction" type="button" aria-describedby="task-sort-description" aria-label="Sort ascending" title="Sort ascending">
                  <span class="fluent-icon" aria-hidden="true">&#xE74A;</span>
                </button>
              </div>
              <span id="task-sort-description" class="task-sort-description sr-only" aria-live="polite">Shows work in this order: overdue, urgent, ready active work, waiting, can wait, then finished. Within each group, earlier deadlines come first. Ascending uses this order.</span>
            </div>
          </div>

          <p id="task-view-description" class="task-view-description"></p>
          <div id="task-filter-summary" class="task-filter-summary" hidden>
            <div id="task-filter-chips" class="task-filter-chips" aria-label="Active task filters"></div>
            <button id="task-filter-clear" class="task-filter-clear" type="button" hidden>Clear</button>
          </div>

          <div id="task-selection-bar" class="task-selection-bar" role="toolbar" aria-label="Selected task actions" hidden>
            <label class="task-selection-all">
              <input id="task-select-all" type="checkbox" aria-label="Select all visible tasks">
              <span>Select all</span>
            </label>
            <div class="task-selection-actions">
              <button id="task-bulk-move-list" class="secondary-button" type="button">Move selected to list</button>
              <button id="task-bulk-star" class="secondary-button" type="button">Star</button>
              <button id="task-bulk-unstar" class="secondary-button" type="button">Unstar</button>
              <button id="task-bulk-restore" class="secondary-button" type="button" hidden>Restore</button>
              <button id="task-bulk-trash" class="secondary-button danger-button" type="button">Move all selected to Trash</button>
              <button id="task-bulk-delete-permanently" class="secondary-button danger-button" type="button" hidden>Delete all selected permanently</button>
              <button id="task-selection-cancel" class="task-selection-cancel" type="button">Done</button>
            </div>
          </div>

          <div id="task-list" class="task-list" aria-label="Tasks" tabindex="0"></div>
          </aside>

          <div id="layout-resizer" class="layout-resizer" role="separator" aria-label="Resize task list" aria-orientation="vertical" tabindex="0"></div>

          <section class="task-editor-panel" aria-label="Task details">
            <div id="task-empty-details" class="empty-list" hidden>
              <strong>No task selected</strong>
              <span>Select a task to see its details.</span>
            </div>
            <form id="task-form" class="task-form">
            <div class="task-title-rail">
              <input
                id="task-title"
                class="title-input"
                type="text"
                autocomplete="off"
                aria-label="Task title"
                placeholder="Select or create a task"
                required
                disabled>
              <p id="task-status-label" class="eyebrow" role="status" aria-live="polite">No task selected</p>
              <span id="task-id-label" class="task-id-reference task-detail-id" aria-label="Task ID" title="Task ID" hidden></span>
              <button id="task-detail-context-menu-button" class="task-detail-context-menu-button" type="button" aria-label="More task actions" aria-keyshortcuts="F7" title="More task actions (F7)" aria-haspopup="menu" aria-controls="task-action-menu" aria-expanded="false" disabled hidden>
                <span aria-hidden="true">&hellip;</span>
              </button>
            </div>

            <div id="task-read-only-notice" class="task-read-only-notice" role="status" hidden>
              <span class="task-read-only-icon fluent-icon" aria-hidden="true">&#xE72E;</span>
              <span class="task-read-only-copy">
                <strong id="task-read-only-title">Task is read only</strong>
                <span id="task-read-only-message">Reopen this task to make changes.</span>
              </span>
              <button id="task-read-only-reopen-button" class="secondary-button" type="button">Reopen to edit</button>
            </div>

            <div id="task-hidden-context" class="task-hidden-context" hidden>
              <span id="task-hidden-context-summary"></span>
              <button id="task-hidden-context-toggle" class="secondary-button" type="button" aria-expanded="false">Show additional details</button>
            </div>
            <div id="task-editable-details" class="task-editable-details">
              <div class="metadata-grid">
                <label class="field-block task-list-field" for="task-list-owner">
                  <span>List</span>
                  <select id="task-list-owner" required disabled></select>
                </label>
                <label class="field-block" for="task-type">
                  <span>Task type</span>
                  <select id="task-type" required disabled></select>
                </label>
                <label class="field-block" for="task-priority">
                  <span>Priority</span>
                  <select id="task-priority" disabled></select>
                </label>
                <label class="field-block" for="task-deadline">
                  <span>Deadline</span>
                  <input id="task-deadline" type="date" disabled>
                </label>
                <div class="field-block waiting-field">
                  <label for="waiting-text">Waiting for</label>
                  <div class="waiting-input-row">
                    <input id="waiting-text" type="text" autocomplete="off" disabled>
                    <button id="waiting-clear-button" class="secondary-button" type="button" aria-label="Clear waiting message" title="Clear waiting message" hidden>Clear</button>
                  </div>
                </div>
                <label class="field-block tags-field" for="task-tags">
                  <span>Tags</span>
                  <select id="task-tags" multiple disabled></select>
                  <small class="field-help">Type a tag, then press Enter to add it.</small>
                </label>
              </div>

              <div class="ownership-grid" hidden>
                <label class="field-block owner-field" for="task-owner" hidden>
                  <span>Owner</span>
                  <input id="task-owner" type="text" autocomplete="off" disabled>
                  <small class="field-help">Person or team accountable for the task.</small>
                </label>
                <label class="field-block responsible-field" for="task-responsible" hidden>
                  <span>Responsible</span>
                  <input id="task-responsible" type="text" autocomplete="off" disabled>
                  <small class="field-help">Person expected to perform or coordinate the work.</small>
                </label>
              </div>

              <div class="source-grid" hidden>
                <label class="field-block" for="task-source">
                  <span>Source</span>
                  <select id="task-source" disabled></select>
                </label>
                <label class="field-block" for="task-source-reference">
                  <span>Source reference</span>
                  <input id="task-source-reference" type="text" autocomplete="off" disabled>
                </label>
                <label class="field-block" for="task-source-url">
                  <span>Source URL</span>
                  <input id="task-source-url" type="url" autocomplete="off" disabled>
                </label>
              </div>
            </div>

            <section id="task-read-only-details" class="task-read-only-details" aria-label="Task details" hidden></section>

            <div id="task-editable-body" class="task-editable-body">
              <div class="body-header">
                <label class="field-label" for="text-body">Body</label>
              </div>
              <div id="editor-host" class="editor-host">
                <textarea id="text-body"></textarea>
              </div>
              <div
                id="editor-height-resizer"
                class="editor-height-resizer"
                role="separator"
                aria-label="Resize editor height"
                aria-orientation="horizontal"
                aria-valuemin="${minimumEditorHeight}"
                aria-valuemax="${maximumEditorHeight}"
                aria-valuenow="${defaultEditorHeight}"
                aria-valuetext="${defaultEditorHeight} pixels"
                aria-disabled="true"
                tabindex="-1"
                title="Drag vertically to resize the editor"
                hidden>
                <span class="editor-height-resizer-grip" aria-hidden="true"></span>
              </div>
            </div>

            <section id="task-read-only-body" class="task-read-only-body" aria-labelledby="task-read-only-body-title" hidden>
              <div class="task-read-only-section-header">
                <h3 id="task-read-only-body-title">Body</h3>
              </div>
              <div id="task-read-only-body-content" class="task-read-only-body-content"></div>
              <button
                id="task-read-only-body-toggle"
                class="task-read-only-body-toggle"
                type="button"
                aria-expanded="false"
                hidden>Show full body</button>
            </section>

            <section class="relationships-section" aria-labelledby="relationships-title" hidden>
              <div class="relationships-header"><h3 id="relationships-title">Relationships</h3></div>
              <div id="relationships-list" class="relationships-list"><span class="empty-relationships">No relationships.</span></div>
              <div class="relationship-add-form">
                <select id="relationship-type" aria-label="Relationship type" disabled></select>
                <select id="relationship-task" aria-label="Related task" disabled></select>
                <button id="relationship-add-button" class="secondary-button" type="button" disabled>Add</button>
              </div>
            </section>

            <section class="checklist-section" aria-labelledby="checklist-title">
              <div class="checklist-header">
                <h3 id="checklist-title">Checklist</h3>
                <span id="checklist-progress"></span>
              </div>
              <div id="checklist-list" class="checklist-list"><span class="empty-checklist">No checklist items.</span></div>
              <div class="checklist-add-form">
                <label class="sr-only" for="checklist-new-text">New checklist item</label>
                <input id="checklist-new-text" type="text" placeholder="Add checklist item" autocomplete="off" disabled>
                <button id="checklist-add-button" class="secondary-button" type="button" disabled>Add</button>
              </div>
            </section>

            <section class="attachments-section" aria-labelledby="attachments-title">
              <div class="attachments-header">
                <h3 id="attachments-title">Attachments</h3>
                <div class="attachment-actions">
                  <input id="attachment-file" class="sr-only" type="file" disabled>
                  <button id="attachment-add-button" class="secondary-button" type="button" disabled>Add file</button>
                </div>
              </div>
              <div id="attachment-list" class="attachment-list"><span class="empty-attachments">No attachments.</span></div>
            </section>

            <section class="timeline-section" aria-labelledby="timeline-title">
              <div class="timeline-header">
                <h3 id="timeline-title">Timeline</h3>
                <label for="timeline-filter" class="sr-only">Timeline activity</label>
                <select id="timeline-filter" aria-label="Timeline activity">
                  <option value="all">All activity</option>
                  <option value="comments">Comments</option>
                  <option value="changes">Changes</option>
                </select>
                <button id="jump-to-comment" class="secondary-button" type="button">Go to comment box</button>
              </div>
              <div id="timeline-list" class="timeline-list" aria-live="polite">
                <div class="empty-timeline">No timeline.</div>
              </div>
              <div id="comment-form" class="comment-form">
                <label class="sr-only" for="comment-text">Comment</label>
                <textarea id="comment-text" rows="2" placeholder="Comment" disabled></textarea>
                <button id="comment-add-button" class="secondary-button" type="button" disabled>Add comment</button>
              </div>
            </section>
            </form>
          </section>
        </div>

        <div id="list-picker-overlay" class="modal-overlay" hidden>
          <section class="list-picker" role="dialog" aria-modal="true" aria-label="Switch lists">
            <div class="list-picker-search">
              <span class="fluent-icon" aria-hidden="true">&#xE721;</span>
              <input id="list-picker-query" type="text" autocomplete="off" placeholder="Search lists" aria-label="Search lists"
                role="combobox" aria-controls="list-picker-options" aria-expanded="true" aria-autocomplete="list">
              <button type="button" id="list-picker-cancel" aria-label="Cancel" title="Cancel (Esc)">Esc</button>
            </div>
            <div id="list-picker-options" role="listbox" aria-label="Task lists"></div>
            <div id="list-picker-empty" role="status" hidden>No matching lists</div>
          </section>
        </div>

        <div id="first-run-overlay" class="modal-overlay first-run-overlay" hidden>
          <section
            class="settings-dialog first-run-dialog"
            role="dialog"
            aria-modal="true"
            aria-labelledby="first-run-title"
            aria-describedby="first-run-description first-run-removal-note first-run-help-note">
            <header class="first-run-heading">
              <p class="first-run-kicker">Start your way</p>
              <h2 id="first-run-title">No tasks yet</h2>
              <p id="first-run-description">Create your first task, or explore OKF Todo with 50 clearly marked sample tasks.</p>
            </header>
            <div class="first-run-actions">
              <button id="first-run-new-task-button" class="first-run-choice first-run-choice-primary" type="button">
                <span class="first-run-choice-copy">
                  <strong>Create first task</strong>
                  <span>Start with a clean slate and add your first task.</span>
                </span>
                <span class="first-run-choice-arrow fluent-icon" aria-hidden="true">&#xE76C;</span>
              </button>
              <button id="first-run-sample-button" class="first-run-choice first-run-choice-sample" type="button">
                <span class="first-run-choice-copy">
                  <strong class="sample-data-action-label">Explore with sample data</strong>
                  <span>Load 50 sample tasks to explore OKF Todo features.</span>
                  <span id="first-run-removal-note" class="first-run-removal-note">Sample data is easy to remove anytime from Settings → Sample data.<br>Tasks you create yourself are left alone.</span>
                </span>
                <span class="first-run-choice-status" aria-hidden="true">
                  <span class="button-spinner" hidden></span>
                  <span class="first-run-choice-arrow fluent-icon">&#xE76C;</span>
                </span>
              </button>
            </div>
            <footer class="first-run-footer">
              <p id="first-run-help-note" class="first-run-help-note">
                <span class="first-run-help-icon fluent-icon" aria-hidden="true">&#xE897;</span>
                <span><strong>Help</strong> contains detailed guides for the OKF data layer and MCP server with Codex or Claude Code.</span>
              </p>
              <button id="first-run-skip-button" class="first-run-skip-action" type="button">Skip</button>
            </footer>
          </section>
        </div>

        <div id="shortcuts-overlay" class="modal-overlay" hidden>
          <section class="shortcuts-dialog" role="dialog" aria-modal="true" aria-labelledby="shortcuts-title">
            <header class="shortcuts-header">
              <h2 id="shortcuts-title">${keyboardIcon} Keyboard shortcuts</h2>
              <label class="shortcuts-search">
                <span class="fluent-icon" aria-hidden="true">&#xE721;</span>
                <input id="shortcuts-query" type="search" placeholder="Find an action or key" aria-label="Find an action or key" autocomplete="off">
              </label>
              <button id="shortcuts-close" type="button" aria-label="Close keyboard shortcuts" title="Close (Esc)">Esc</button>
            </header>
            <div id="shortcuts-body" tabindex="0" role="region" aria-label="Shortcut groups">
              <div id="shortcuts-groups"></div>
              <p id="shortcuts-status" role="status" hidden></p>
            </div>
          </section>
        </div>

        <div id="help-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog help-dialog" role="dialog" aria-modal="true" aria-labelledby="help-title">
            <header class="settings-header help-header">
              <div>
                <p class="eyebrow">User guides</p>
                <h2 id="help-title">Help</h2>
              </div>
              <button id="help-close-button" class="icon-button" type="button" aria-label="Close help" title="Close">&times;</button>
            </header>

            <div class="help-layout">
              <nav class="help-topic-list" aria-label="Help topics">
                <button class="help-topic-button is-active" type="button" data-help-topic="using-okf-todo" aria-current="page">
                  <strong>Using OKF Todo</strong>
                  <span>Create, organize, and finish tasks</span>
                </button>
                <button class="help-topic-button" type="button" data-help-topic="okf-layer">
                  <strong>OKF layer</strong>
                  <span>Context graph and command adapter</span>
                </button>
                <button class="help-topic-button" type="button" data-help-topic="mcp-server">
                  <strong>MCP server</strong>
                  <span>Connect an AI client and use tools</span>
                </button>
              </nav>

              <div id="help-content" class="help-content" tabindex="0" aria-live="polite">
                <p class="help-loading">Loading help...</p>
              </div>
            </div>
          </section>
        </div>

        <div id="settings-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog setup-dialog preferences-dialog" role="dialog" aria-modal="true" aria-labelledby="settings-title">
            <header class="settings-header preferences-header">
              <h2 id="settings-title">Settings</h2>
              <button id="settings-close-button" class="secondary-button preferences-close-button" type="button">Close</button>
            </header>

            <div class="preferences-layout">
              <nav class="preferences-nav" aria-label="Preference sections">
                <button class="preferences-nav-button is-active" type="button" data-preference-section="general" aria-current="page">General</button>
                <button class="preferences-nav-button" type="button" data-preference-section="appearance">Appearance</button>
                <button class="preferences-nav-button" type="button" data-preference-section="task-details">Task details</button>
                <button class="preferences-nav-button" type="button" data-preference-section="data-values">Data &amp; values</button>
                <button class="preferences-nav-button" type="button" data-preference-section="database">Data &amp; maintenance</button>
                <button class="preferences-nav-button" type="button" data-preference-section="sample-data">Sample data</button>
              </nav>

              <div class="preferences-content" tabindex="0">
                <header class="preferences-content-header">
                  <h3 id="preferences-panel-title">General</h3>
                </header>

                <section class="preferences-page" data-preference-panel="general" aria-labelledby="preferences-editor-title">
                  <h4 id="preferences-editor-title">Editor</h4>
                  <div class="preference-row">
                    <div class="preference-row-copy">
                      <strong>Editor mode</strong>
                      <span>Choose the default editor for viewing and editing task notes.</span>
                    </div>
                    <div class="preferences-segmented-control" data-preference-select="editor-mode" role="group" aria-label="Editor mode">
                      <button class="preference-choice" type="button" data-value="HTML" aria-pressed="false">HTML</button>
                      <button class="preference-choice" type="button" data-value="MARKDOWN" aria-pressed="false">Markdown</button>
                    </div>
                    <select id="editor-mode" class="sr-only preference-native-control" aria-hidden="true" tabindex="-1" disabled>
                      <option value="HTML">HTML</option>
                      <option value="MARKDOWN">Markdown</option>
                    </select>
                  </div>

                  <div class="preferences-subsection-heading">
                    <h4>Saving</h4>
                    <p>Control how OKF Todo handles unsaved edits when switching tasks or finishing work.</p>
                  </div>

                  <div class="preference-row">
                    <div class="preference-row-copy">
                      <strong>Unsaved changes</strong>
                      <span>Choose whether OKF Todo shows a warning dialog or saves automatically before switching tasks, switching views, completing, or cancelling.</span>
                    </div>
                    <div class="preferences-segmented-control" data-preference-select="unsaved-changes-action" role="group" aria-label="Unsaved changes">
                      <button class="preference-choice" type="button" data-value="ASK" aria-pressed="false">Show warning dialog</button>
                      <button class="preference-choice" type="button" data-value="SAVE" aria-pressed="false">Save automatically</button>
                    </div>
                    <select id="unsaved-changes-action" class="sr-only preference-native-control" aria-hidden="true" tabindex="-1">
                      <option value="ASK">Show warning dialog</option>
                      <option value="SAVE">Save automatically</option>
                    </select>
                  </div>

                  <div class="preferences-subsection-heading">
                    <h4>Finishing tasks</h4>
                    <p>Choose what happens in the task list when you complete or cancel a task.</p>
                  </div>

                  <div class="preference-row">
                    <div class="preference-row-copy">
                      <strong>After completing or cancelling</strong>
                      <span>Stay in the current view with an Undo popup, or switch to the Completed or All view.</span>
                    </div>
                    <div class="preferences-segmented-control" data-preference-select="finished-task-navigation" role="group" aria-label="After completing or cancelling">
                      <button class="preference-choice" type="button" data-value="STAY_WITH_UNDO" aria-pressed="false">Stay in view (Undo)</button>
                      <button class="preference-choice" type="button" data-value="SWITCH_TO_VIEW" aria-pressed="false">Switch to view</button>
                    </div>
                    <select id="finished-task-navigation" class="sr-only preference-native-control" aria-hidden="true" tabindex="-1">
                      <option value="STAY_WITH_UNDO">Stay in view (Undo)</option>
                      <option value="SWITCH_TO_VIEW">Switch to view</option>
                    </select>
                  </div>
                </section>

                <section class="preferences-page" data-preference-panel="appearance" aria-labelledby="preferences-display-title" hidden>
                  <h4 id="preferences-display-title">Display</h4>
                  <div class="preference-row">
                    <div class="preference-row-copy">
                      <strong>Color scheme</strong>
                      <span>Choose how OKF Todo looks.</span>
                    </div>
                    <div class="preferences-segmented-control" data-preference-select="color-scheme" role="group" aria-label="Color scheme">
                      <button class="preference-choice" type="button" data-value="LIGHT" aria-pressed="false">Light</button>
                      <button class="preference-choice" type="button" data-value="DARK" aria-pressed="false">Dark</button>
                    </div>
                    <select id="color-scheme" class="sr-only preference-native-control" aria-hidden="true" tabindex="-1">
                      <option value="LIGHT">Light</option>
                      <option value="DARK">Dark</option>
                    </select>
                  </div>

                  <div class="preference-row">
                    <div class="preference-row-copy">
                      <strong>Font size</strong>
                      <span>Adjust text throughout the OKF Todo interface.</span>
                    </div>
                    <div class="preferences-segmented-control preferences-font-size-control" data-preference-select="font-size" role="group" aria-label="Font size">
                      <button class="preference-choice" type="button" data-value="SMALLEST" aria-pressed="false">Smallest</button>
                      <button class="preference-choice" type="button" data-value="SMALL" aria-pressed="false">Small</button>
                      <button class="preference-choice" type="button" data-value="STANDARD" aria-pressed="false">Standard</button>
                      <button class="preference-choice" type="button" data-value="LARGE" aria-pressed="false">Large</button>
                      <button class="preference-choice" type="button" data-value="LARGEST" aria-pressed="false">Largest</button>
                    </div>
                    <select id="font-size" class="sr-only preference-native-control" aria-hidden="true" tabindex="-1">
                      <option value="SMALLEST">Smallest</option>
                      <option value="SMALL">Small</option>
                      <option value="STANDARD">Standard</option>
                      <option value="LARGE">Large</option>
                      <option value="LARGEST">Largest</option>
                    </select>
                  </div>

                  <div class="preference-row">
                    <div class="preference-row-copy">
                      <strong>Task layout</strong>
                      <span>Choose how the task list and task details are arranged.</span>
                    </div>
                    <div class="preferences-segmented-control preferences-layout-control" data-preference-select="layout-mode" role="group" aria-label="Task layout">
                      <button class="preference-choice" type="button" data-value="AUTO" aria-pressed="false">Auto</button>
                      <button class="preference-choice" type="button" data-value="SIDE_BY_SIDE" aria-pressed="false">Side by side</button>
                      <button class="preference-choice" type="button" data-value="STACKED" aria-pressed="false">Stacked</button>
                    </div>
                    <select id="layout-mode" class="sr-only preference-native-control" aria-hidden="true" tabindex="-1">
                      <option value="AUTO">Auto</option>
                      <option value="SIDE_BY_SIDE">Side by side</option>
                      <option value="STACKED">Stacked</option>
                    </select>
                  </div>

                  <div class="preference-row">
                    <div class="preference-row-copy">
                      <strong>Task filter layout</strong>
                      <span>Choose a compact Filters panel or keep every filter visible.</span>
                    </div>
                    <div class="preferences-segmented-control" data-preference-select="task-filter-layout" role="group" aria-label="Task filter layout">
                      <button class="preference-choice" type="button" data-value="COMPACT" aria-pressed="false">Compact</button>
                      <button class="preference-choice" type="button" data-value="EXPANDED" aria-pressed="false">Expanded</button>
                    </div>
                    <select id="task-filter-layout" class="sr-only preference-native-control" aria-hidden="true" tabindex="-1">
                      <option value="COMPACT">Compact</option>
                      <option value="EXPANDED">Expanded</option>
                    </select>
                  </div>

                  <div class="preference-row">
                    <div class="preference-row-copy">
                      <strong>Upcoming deadline highlight (days)</strong>
                      <span>Show active deadlines less than this many days ahead with red text and a red border. Set 0 to highlight overdue tasks only.</span>
                    </div>
                    <input
                      id="upcoming-deadline-days"
                      class="preference-number-input"
                      type="number"
                      min="0"
                      max="365"
                      step="1"
                      inputmode="numeric"
                      aria-label="Upcoming deadline highlight (days)"
                      value="14">
                  </div>
                </section>

                <section class="preferences-page" data-preference-panel="task-details" aria-labelledby="preferences-task-details-title" hidden>
                  <h4 id="preferences-task-details-title">Task details</h4>
                  <label class="preference-row preference-toggle-row" for="show-source-fields">
                    <span class="preference-row-copy">
                      <strong>Show source fields</strong>
                      <span>Display source, source reference, and source URL fields.</span>
                    </span>
                    <input id="show-source-fields" type="checkbox" role="switch">
                  </label>

                  <label class="preference-row preference-toggle-row" for="show-owner">
                    <span class="preference-row-copy">
                      <strong>Show owner</strong>
                      <span>Display the optional task owner with the task details above the body.</span>
                    </span>
                    <input id="show-owner" type="checkbox" role="switch">
                  </label>

                  <label class="preference-row preference-toggle-row" for="show-responsible">
                    <span class="preference-row-copy">
                      <strong>Show responsible</strong>
                      <span>Display the optional responsible person with the task details above the body.</span>
                    </span>
                    <input id="show-responsible" type="checkbox" role="switch">
                  </label>

                  <label class="preference-row preference-toggle-row" for="show-relationships">
                    <span class="preference-row-copy">
                      <strong>Show relationships</strong>
                      <span>Display related tasks and linked items.</span>
                    </span>
                    <input id="show-relationships" type="checkbox" role="switch">
                  </label>

                  <div class="preferences-subsection-heading">
                    <h4>Finished task editing</h4>
                    <p>Choose whether completed and cancelled work stays directly editable.</p>
                  </div>

                  <label class="preference-row preference-toggle-row" for="allow-editing-completed-tasks">
                    <span class="preference-row-copy">
                      <strong>Allow editing completed tasks</strong>
                      <span>When off, completed tasks are read only until reopened.</span>
                    </span>
                    <input id="allow-editing-completed-tasks" type="checkbox" role="switch">
                  </label>

                  <label class="preference-row preference-toggle-row" for="allow-editing-cancelled-tasks">
                    <span class="preference-row-copy">
                      <strong>Allow editing cancelled tasks</strong>
                      <span>When off, cancelled tasks are read only until reopened.</span>
                    </span>
                    <input id="allow-editing-cancelled-tasks" type="checkbox" role="switch">
                  </label>
                </section>

                <section class="preferences-page preferences-data-group" data-preference-panel="data-values" aria-labelledby="preferences-data-values-title" hidden>
                  <h4 id="preferences-data-values-title">Lookup values</h4>
                  <button id="lookup-reset-all-colors-button" class="preference-action-row" type="button">
                    <span class="preference-row-copy">
                      <strong>Reset all colors</strong>
                      <span>Restore standard colors for task types, priorities, and statuses. Custom values and other settings stay unchanged. You will be asked to confirm.</span>
                    </span>
                    <span class="preference-row-action">Reset</span>
                  </button>
                  <p id="lookup-reset-all-colors-status" class="settings-help preference-status" role="status" aria-live="polite"></p>
                  <div id="lookup-settings-groups" class="lookup-group-buttons preferences-management-list" aria-label="Lookup groups"></div>
                  <button id="tag-settings-button" class="lookup-group-button preference-action-row" type="button">
                    <span class="preference-row-copy">
                      <strong>Tags</strong>
                      <span>Rename, merge, or remove task tags.</span>
                    </span>
                    <span class="preference-row-action"><span id="tag-settings-count"></span> Manage</span>
                  </button>
                </section>

                <section class="preferences-page preferences-database-page" data-preference-panel="database" aria-labelledby="preferences-database-title" hidden>
                  <h4 id="preferences-database-title">Protect and manage your data</h4>
                  <p class="preferences-page-intro">Configure automatic backups, save or restore a database file, or replace the entire database.</p>

                  <div class="preferences-subsection-heading database-subsection-heading">
                    <h4>Automatic backups</h4>
                    <p>OKF Todo saves one dated backup on each active day and updates a latest backup (okf-todo-latest.db) when you close the app after changes. Local folders, OneDrive, and network folders are safe backup destinations.</p>
                  </div>
                  <label class="preference-row preference-toggle-row" for="auto-backup-enabled">
                    <span class="preference-row-copy">
                      <strong>Automatic backups</strong>
                      <span>Save one dated backup per active day and update okf-todo-latest.db on close when tasks change.</span>
                    </span>
                    <input id="auto-backup-enabled" type="checkbox" role="switch" checked>
                  </label>
                  <div class="preference-row">
                    <div class="preference-row-copy">
                      <strong>Daily backups to keep</strong>
                      <span>Older daily backups are removed automatically. Manual backups and okf-todo-latest.db stay untouched.</span>
                    </div>
                    <div class="preferences-segmented-control preferences-retention-control" data-preference-select="auto-backup-retention" role="group" aria-label="Daily backups to keep">
                      <button class="preference-choice" type="button" data-value="7" aria-pressed="false">7</button>
                      <button class="preference-choice is-selected" type="button" data-value="14" aria-pressed="true">14</button>
                      <button class="preference-choice" type="button" data-value="30" aria-pressed="false">30</button>
                    </div>
                    <select id="auto-backup-retention" class="sr-only preference-native-control" aria-hidden="true" tabindex="-1">
                      <option value="7">7</option>
                      <option value="14" selected>14</option>
                      <option value="30">30</option>
                    </select>
                  </div>
                  <div class="preference-row auto-backup-folder-row">
                    <div class="preference-row-copy">
                      <strong>Backup folder</strong>
                      <span id="auto-backup-directory" class="auto-backup-directory-path"></span>
                    </div>
                    <div class="auto-backup-folder-actions">
                      <button id="auto-backup-reset-folder-button" class="secondary-button" type="button" hidden>Use default folder</button>
                      <button id="auto-backup-choose-folder-button" class="secondary-button" type="button">Change folder</button>
                    </div>
                  </div>
                  <p id="auto-backup-status" class="settings-help preference-status" role="status" aria-live="polite"></p>

                  <div class="preferences-subsection-heading database-subsection-heading">
                    <h4>Manual backup and restore</h4>
                    <p>A safety backup is created automatically before a restore is applied.</p>
                  </div>
                  <button id="backup-database-button" class="preference-action-row" type="button">
                    <span class="preference-row-copy">
                      <strong>Create backup</strong>
                      <span>Choose where to save a validated copy of the current database.</span>
                    </span>
                    <span class="preference-row-action">Back up</span>
                  </button>
                  <button id="restore-database-button" class="preference-action-row" type="button">
                    <span class="preference-row-copy">
                      <strong>Restore from a file</strong>
                      <span>Select a valid SQLite database. Its original filename does not matter and the selected file stays unchanged.</span>
                    </span>
                    <span class="preference-row-action">Restore</span>
                  </button>
                  <p id="backup-database-status" class="settings-help preference-status" role="status" aria-live="polite"></p>

                  <div class="database-danger-zone">
                    <div class="preferences-subsection-heading database-subsection-heading">
                      <h4>Danger zone</h4>
                      <p>Resetting permanently replaces the entire database. Every task, attachment, comment, list, lookup customization, and history entry is removed. Window, layout, and appearance preferences stay unchanged.</p>
                    </div>
                    <div class="database-danger-actions">
                      <button id="reset-empty-database-button" class="secondary-button danger-button" type="button">Reset to empty</button>
                      <button id="reset-sample-database-button" class="secondary-button danger-button" type="button">Reset with sample data</button>
                    </div>
                    <p class="database-danger-note">This is not the way to remove sample tasks. Open <strong>Sample data</strong> in Settings and use <strong>Remove sample data</strong> to preserve your own work.</p>
                  </div>
                </section>

                <section class="preferences-page preferences-sample-data-page" data-preference-panel="sample-data" aria-labelledby="preferences-sample-data-title" hidden>
                  <h4 id="preferences-sample-data-title">Explore with sample tasks</h4>
                  <p class="preferences-page-intro">Sample tasks are marked inside the database, so OKF Todo can remove only those tasks later while leaving your own work untouched.</p>
                  <div id="database-sample-summary" class="database-summary" aria-live="polite"></div>
                  <button id="add-sample-data-button" class="preference-action-row" type="button">
                    <span class="preference-row-copy">
                      <strong>Add sample data</strong>
                      <span>Add 50 clearly marked tasks to explore. Remove them anytime; tasks you create yourself are left alone.</span>
                    </span>
                    <span class="preference-row-action">
                      <span class="button-spinner" aria-hidden="true" hidden></span>
                      <span class="sample-data-action-label">Add samples</span>
                    </span>
                  </button>
                  <button id="remove-sample-data-button" class="preference-action-row" type="button" hidden>
                    <span class="preference-row-copy">
                      <strong>Remove sample data</strong>
                      <span>Delete only the tasks that OKF Todo marked as sample data, including their related content.</span>
                    </span>
                    <span class="preference-row-action">Remove samples</span>
                  </button>
                  <p id="sample-data-status" class="settings-help preference-status" role="status" aria-live="polite"></p>
                </section>
              </div>
            </div>
          </section>
        </div>

        <div id="database-reset-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog database-reset-dialog" role="dialog" aria-modal="true" aria-labelledby="database-reset-title" aria-describedby="database-reset-warning">
            <header class="settings-header">
              <div>
                <p class="eyebrow">Permanent database replacement</p>
                <h2 id="database-reset-title">Reset the entire database?</h2>
              </div>
            </header>
            <div class="database-reset-warning" id="database-reset-warning">
              <strong>This cannot be undone from inside OKF Todo.</strong>
              <p id="database-reset-scope"></p>
              <p>A dated safety backup will be created, but you should still make your own backup before continuing.</p>
            </div>
            <label class="settings-field" for="database-reset-confirmation">
              <span>Type <strong>RESET DATABASE</strong> to confirm</span>
              <input id="database-reset-confirmation" type="text" autocomplete="off" spellcheck="false">
            </label>
            <p id="database-reset-error" class="form-error" hidden></p>
            <div class="modal-actions">
              <button id="database-reset-cancel-button" class="secondary-button" type="button">Cancel</button>
              <button id="database-reset-confirm-button" class="danger-confirm-button" type="button" disabled>Reset database</button>
            </div>
          </section>
        </div>

        <div id="database-restart-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog database-restart-dialog" role="dialog" aria-modal="true" aria-labelledby="database-restart-title">
            <header class="settings-header">
              <div>
                <p class="eyebrow">Database ready</p>
                <h2 id="database-restart-title">Restart OKF Todo to finish</h2>
              </div>
            </header>
            <p id="database-restart-message"></p>
            <dl class="database-operation-details">
              <div><dt>Managed database</dt><dd id="database-restart-target"></dd></div>
              <div><dt>Safety backup</dt><dd id="database-restart-backup"></dd></div>
            </dl>
            <p class="database-restart-note">Close the app now. The prepared database will replace the current <strong>okf-todo.db</strong> safely at the next start.</p>
            <div class="modal-actions">
              <button id="database-close-application-button" type="button">Close OKF Todo</button>
            </div>
          </section>
        </div>

        <div id="lookup-list-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog lookup-list-dialog" role="dialog" aria-modal="true" aria-labelledby="lookup-list-title">
            <header class="settings-header">
              <h2 id="lookup-list-title">Lookup values</h2>
              <button id="lookup-list-close-button" class="icon-button" type="button" aria-label="Close lookup list" title="Close">&times;</button>
            </header>

            <div id="lookup-list-items" class="lookup-list-items"></div>

            <div class="modal-actions">
              <button id="lookup-list-done-button" class="secondary-button" type="button">Close</button>
              <button id="lookup-list-new-button" type="button">New</button>
            </div>
          </section>
        </div>

        <div id="lookup-edit-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog lookup-edit-dialog" role="dialog" aria-modal="true" aria-labelledby="lookup-edit-title">
            <header class="settings-header">
              <h2 id="lookup-edit-title">Lookup value</h2>
            </header>

            <div class="lookup-edit-grid">
              <label class="settings-field" for="lookup-edit-code">
                <span>Code</span>
                <input id="lookup-edit-code" type="text" autocomplete="off">
              </label>
              <label class="settings-field" for="lookup-edit-name">
                <span>Name</span>
                <input id="lookup-edit-name" type="text" autocomplete="off" required>
              </label>
              <label class="settings-field lookup-description-edit" for="lookup-edit-description">
                <span>Description</span>
                <input id="lookup-edit-description" type="text" autocomplete="off">
              </label>
              <fieldset class="lookup-color-field">
                <legend>Background</legend>
                <div id="lookup-background-swatches" class="lookup-swatch-grid"></div>
                <input id="lookup-edit-background-color" type="hidden">
              </fieldset>
              <fieldset class="lookup-color-field">
                <legend>Text</legend>
                <div id="lookup-text-choices" class="lookup-text-choices"></div>
                <input id="lookup-edit-foreground-color" type="hidden">
              </fieldset>
            </div>

            <div class="lookup-edit-options">
              <label class="lookup-check">
                <input id="lookup-edit-is-active" type="checkbox">
                <span>Active</span>
              </label>
              <label class="lookup-check">
                <input id="lookup-edit-is-selected" type="checkbox">
                <span>Default</span>
              </label>
              <button id="lookup-reset-colors-button" class="secondary-button" type="button" hidden>Reset colors</button>
              <span id="lookup-edit-preview" class="lookup-edit-preview"></span>
            </div>

            <p id="lookup-edit-error" class="form-error" hidden></p>

            <div class="modal-actions">
              <button id="lookup-edit-delete-button" class="secondary-button danger-button lookup-delete-button" type="button" hidden>Delete</button>
              <button id="lookup-edit-cancel-button" class="secondary-button" type="button">Cancel</button>
              <button id="lookup-edit-save-button" type="button" data-save-shortcut aria-keyshortcuts="F8" title="Save (F8)">Save</button>
            </div>
          </section>
        </div>

        <div id="tag-list-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog tag-list-dialog" role="dialog" aria-modal="true" aria-labelledby="tag-list-title">
            <header class="settings-header">
              <h2 id="tag-list-title">Tags</h2>
              <button id="tag-list-close-button" class="icon-button" type="button" aria-label="Close tag list" title="Close">&times;</button>
            </header>

            <div id="tag-list-items" class="tag-list-items"></div>

            <div class="modal-actions">
              <button id="tag-list-done-button" class="secondary-button" type="button">Close</button>
            </div>
          </section>
        </div>

        <div id="tag-edit-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog tag-edit-dialog" role="dialog" aria-modal="true" aria-labelledby="tag-edit-title">
            <header class="settings-header">
              <h2 id="tag-edit-title">Edit tag</h2>
            </header>

            <label class="settings-field" for="tag-edit-value">
              <span>Tag</span>
              <input id="tag-edit-value" type="text" autocomplete="off" required>
            </label>

            <p id="tag-edit-usage" class="settings-help"></p>

            <label class="settings-field" for="tag-merge-target">
              <span>Merge into</span>
              <select id="tag-merge-target"></select>
            </label>

            <p class="settings-help">Merge moves every task to the selected tag and permanently deletes this tag.</p>
            <p id="tag-edit-error" class="form-error" hidden></p>

            <div class="modal-actions">
              <button id="tag-edit-delete-button" class="secondary-button danger-button tag-delete-button" type="button" hidden>Delete</button>
              <button id="tag-edit-cancel-button" class="secondary-button" type="button">Cancel</button>
              <button id="tag-edit-merge-button" class="secondary-button" type="button">Merge and delete</button>
              <button id="tag-edit-save-button" type="button" data-save-shortcut aria-keyshortcuts="F8" title="Save (F8)">Save</button>
            </div>
          </section>
        </div>

        <div id="task-lists-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog task-lists-dialog" role="dialog" aria-modal="true" aria-labelledby="task-lists-title">
            <header class="settings-header task-lists-dialog-header">
              <div class="task-lists-dialog-heading">
                <span class="task-lists-dialog-icon fluent-icon" aria-hidden="true">&#xE8FD;</span>
                <div>
                  <p class="eyebrow">Organize work</p>
                  <h2 id="task-lists-title">Manage lists</h2>
                  <p class="task-lists-dialog-intro">Reorder, rename, or delete lists to keep your workspace organized.</p>
                </div>
              </div>
              <button id="task-lists-close-button" class="secondary-button task-lists-close-button" type="button" aria-label="Close Manage lists" title="Close">
                <span class="fluent-icon" aria-hidden="true">&#xE711;</span>
              </button>
            </header>
            <div class="task-list-manager-layout">
              <aside class="task-list-manager-pane" aria-labelledby="task-list-manager-pane-title">
                <div class="task-list-manager-pane-header">
                  <div>
                    <p id="task-list-manager-pane-title" class="task-list-manager-section-label">Your lists</p>
                    <p id="task-list-manager-summary" class="task-list-manager-summary"></p>
                  </div>
                  <button id="task-list-new-button" class="task-list-new-button" type="button">
                    <span class="fluent-icon" aria-hidden="true">&#xE710;</span>
                    <span>New list</span>
                  </button>
                </div>
                <div id="task-lists-manager" class="task-lists-manager" role="listbox" aria-label="Task lists" aria-live="polite"></div>
                <p class="task-list-manager-reorder-note">
                  <span class="fluent-icon" aria-hidden="true">&#xE946;</span>
                  <span>Drag the grip to reorder lists.</span>
                </p>
              </aside>

              <section class="task-list-detail-pane" aria-labelledby="task-list-detail-heading">
                <p id="task-list-detail-mode" class="task-list-manager-section-label">List details</p>
                <h3 id="task-list-detail-heading" class="sr-only">Edit selected list</h3>
                <form id="task-list-detail-form" class="task-list-detail-form">
                  <label class="settings-field" for="task-list-detail-name">
                    <span>List name</span>
                    <input id="task-list-detail-name" type="text" maxlength="120" autocomplete="off" required>
                  </label>
                  <p id="task-list-detail-count" class="task-list-detail-count"></p>
                  <div class="task-list-detail-actions">
                    <button id="task-list-detail-cancel" class="secondary-button" type="button" hidden>Cancel</button>
                    <button id="task-list-detail-save" type="submit" data-save-shortcut aria-keyshortcuts="F8" title="Save changes (F8)">Save changes</button>
                  </div>
                </form>

                <div id="task-list-delete-guidance" class="task-list-delete-guidance">
                  <span class="task-list-guidance-icon fluent-icon" aria-hidden="true">&#xE946;</span>
                  <div>
                    <strong>Moving tasks before deleting</strong>
                    <p>Delete a list only after moving its tasks to another list. This keeps every task and its history safe.</p>
                  </div>
                </div>

                <div id="task-list-danger-zone" class="task-list-danger-zone">
                  <div>
                    <p class="task-list-danger-label">Danger zone</p>
                    <p id="task-list-danger-copy">Deleting a list is permanent and cannot be undone.</p>
                  </div>
                  <button id="task-list-delete-button" class="secondary-button danger-button" type="button">
                    <span class="fluent-icon" aria-hidden="true">&#xE74D;</span>
                    <span>Delete list</span>
                  </button>
                </div>
              </section>
            </div>
            <p id="task-list-manager-error" class="form-error" hidden></p>
          </section>
        </div>

        <div id="task-list-delete-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog task-list-delete-dialog" role="alertdialog" aria-modal="true" aria-labelledby="task-list-delete-title" aria-describedby="task-list-delete-message">
            <header class="settings-header">
              <h2 id="task-list-delete-title">Delete list?</h2>
            </header>
            <p id="task-list-delete-message" class="task-list-delete-warning"></p>
            <label id="task-list-delete-destination-field" class="settings-field" for="task-list-delete-destination">
              <span>Move every task to</span>
              <select id="task-list-delete-destination"></select>
            </label>
            <p id="task-list-delete-error" class="form-error" hidden></p>
            <div class="modal-actions">
              <button id="task-list-delete-cancel" class="secondary-button" type="button">Keep list</button>
              <button id="task-list-delete-confirm" class="danger-button" type="button">Move tasks and delete list</button>
            </div>
          </section>
        </div>

        <div id="task-list-move-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog task-list-move-dialog" role="dialog" aria-modal="true" aria-labelledby="task-list-move-title">
            <header class="settings-header">
              <h2 id="task-list-move-title">Move selected tasks</h2>
            </header>
            <label class="settings-field" for="task-list-move-destination">
              <span>Destination list</span>
              <select id="task-list-move-destination"></select>
            </label>
            <div class="modal-actions">
              <button id="task-list-move-cancel" class="secondary-button" type="button">Cancel</button>
              <button id="task-list-move-confirm" type="button">Move tasks</button>
            </div>
          </section>
        </div>

        <div id="task-export-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog task-export-dialog" role="dialog" aria-modal="true" aria-labelledby="task-export-title" aria-describedby="task-export-intro">
            <header class="task-export-header">
              <div class="task-export-heading">
                <h2 id="task-export-title">Export recipe</h2>
                <span id="task-export-current-title" class="task-export-scope-pill">Current results</span>
                <span id="task-export-current-count" class="task-export-option-count">0</span>
              </div>
              <button id="task-export-close-button" class="secondary-button task-export-close-button" type="button" aria-label="Close export" title="Close">
                <span class="fluent-icon" aria-hidden="true">&#xE711;</span>
              </button>
            </header>

            <p id="task-export-intro" class="sr-only">
              Build the table from left to right, then choose whether its recipe should also order the rows.
            </p>
            <p id="task-export-current-description" class="task-export-current-description">Current search and filters.</p>

            <div class="task-export-presets">
              <label for="task-export-preset">Start with</label>
              <select id="task-export-preset">
                <option value="saved">Saved recipe</option>
                <option value="brief">Brief list</option>
                <option value="support">Support handover</option>
                <option value="full">Full inventory</option>
              </select>
              <button id="task-export-customize" class="secondary-button" type="button" aria-expanded="false" aria-controls="task-export-composer">Customize</button>
            </div>
            <p id="task-export-included-fields" class="task-export-current-description"></p>
            <p class="task-export-current-description">Inventory fields only. Bodies, comments, and attachments are not included.</p>
            <div id="task-export-composer" class="task-export-composer" hidden>
              <aside class="task-export-field-library" aria-labelledby="task-export-fields-title">
                <div class="task-export-section-heading">
                  <div>
                    <strong id="task-export-fields-title">Fields</strong>
                    <span>Add fields to build the column order.</span>
                  </div>
                  <span id="task-export-available-count" class="task-export-field-count"></span>
                </div>
                <label class="task-export-field-search" for="task-export-field-search">
                  <span class="fluent-icon" aria-hidden="true">&#xE721;</span>
                  <input id="task-export-field-search" type="search" placeholder="Search fields" autocomplete="off">
                </label>
                <div id="task-export-field-library-list" class="task-export-field-library-list"></div>
              </aside>

              <section class="task-export-recipe" aria-labelledby="task-export-recipe-title">
                <div class="task-export-section-heading">
                  <div>
                    <strong id="task-export-recipe-title">Export recipe</strong>
                    <span id="task-export-columns-summary">Drag fields to set the table's left-to-right order.</span>
                  </div>
                </div>

                <div class="task-export-row-order" role="group" aria-labelledby="task-export-row-order-title">
                  <span id="task-export-row-order-title" class="sr-only">Row order</span>
                  <button type="button" data-task-export-sort-mode="CURRENT_TASK_ORDER" aria-pressed="true">
                    <span class="fluent-icon" aria-hidden="true">&#xEA37;</span>
                    <span>Keep task queue order</span>
                  </button>
                  <button type="button" data-task-export-sort-mode="RECIPE" aria-pressed="false">
                    <span class="fluent-icon" aria-hidden="true">&#xE8CB;</span>
                    <span>Sort by recipe</span>
                  </button>
                </div>
                <p id="task-export-sort-explanation" class="task-export-sort-explanation"></p>
                <div id="task-export-recipe-list" class="task-export-recipe-list"></div>

                <div class="task-export-live-preview">
                  <div class="task-export-live-preview-heading">
                    <strong>Preview</strong>
                    <span id="task-export-preview-summary"></span>
                  </div>
                  <div id="task-export-preview-table" class="task-export-preview-table"></div>
                </div>
              </section>
            </div>

            <p id="task-export-error" class="form-error" hidden></p>
            <div class="modal-actions task-export-actions">
              <button id="task-export-cancel-button" class="secondary-button" type="button">Cancel</button>
              <button id="task-export-copy-html-button" class="secondary-button" type="button">
                <span class="fluent-icon" aria-hidden="true">&#xE8C8;</span>
                <span>Copy as HTML</span>
              </button>
              <button id="task-export-confirm-button" type="button">
                <span class="fluent-icon" aria-hidden="true">&#xEDE1;</span>
                <span>Export Markdown</span>
              </button>
            </div>
          </section>
        </div>

        <div id="new-task-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog new-task-dialog" role="dialog" aria-modal="true" aria-labelledby="new-task-dialog-title">
            <header class="settings-header">
              <h2 id="new-task-dialog-title">New task</h2>
            </header>

            <label class="settings-field" for="new-task-title-input">
              <span>Title</span>
              <input id="new-task-title-input" type="text" autocomplete="off" required>
            </label>
            <label id="new-task-list-field" class="settings-field" for="new-task-list-select" hidden>
              <span>List</span>
              <select id="new-task-list-select" required></select>
            </label>

            <p id="new-task-error" class="form-error" hidden>Title is required.</p>

            <div class="modal-actions">
              <button id="new-task-cancel-button" class="secondary-button" type="button">Cancel</button>
              <button id="new-task-save-button" type="button" data-save-shortcut aria-keyshortcuts="F8" title="Create task (F8)">Create task</button>
            </div>
          </section>
        </div>

        <div id="unsaved-changes-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog unsaved-dialog" role="dialog" aria-modal="true" aria-labelledby="unsaved-changes-title">
            <header class="settings-header">
              <h2 id="unsaved-changes-title">Unsaved changes</h2>
            </header>

            <p id="unsaved-changes-message" class="settings-help">Save your changes before switching context?</p>

            <div class="modal-actions">
              <button id="unsaved-cancel-button" class="secondary-button" type="button">Cancel</button>
              <button id="unsaved-discard-button" class="secondary-button danger-button" type="button">Discard</button>
              <button id="unsaved-save-button" type="button" data-save-shortcut aria-keyshortcuts="F8" title="Save (F8)">Save</button>
            </div>
          </section>
        </div>

        <div id="complete-wait-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog unsaved-dialog" role="dialog" aria-modal="true" aria-labelledby="complete-wait-title">
            <header class="settings-header">
              <h2 id="complete-wait-title">Clear waiting?</h2>
            </header>

            <p class="settings-help">This task is waiting for <strong id="complete-wait-target"></strong>. Completing it will clear the waiting target.</p>

            <div class="modal-actions">
              <button id="complete-wait-cancel-button" class="secondary-button" type="button">Cancel</button>
              <button id="complete-wait-clear-button" type="button">Clear waiting and complete</button>
            </div>
          </section>
        </div>

        <div id="confirmation-overlay" class="modal-overlay" hidden>
          <section class="settings-dialog confirmation-dialog" role="dialog" aria-modal="true" aria-labelledby="confirmation-title" aria-describedby="confirmation-message">
            <header class="settings-header">
              <h2 id="confirmation-title">Confirm deletion</h2>
            </header>
            <p id="confirmation-message" class="settings-help"></p>
            <div class="modal-actions">
              <button id="confirmation-cancel-button" class="secondary-button" type="button">Cancel</button>
              <button id="confirmation-confirm-button" class="danger-button" type="button">Delete</button>
            </div>
          </section>
        </div>

        <div id="task-action-menu" class="task-action-menu" role="menu" aria-label="Task actions" hidden>
          <button class="task-action-menu-item" type="button" data-task-action="save" role="menuitem" aria-keyshortcuts="F8" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE74E;</span>
            <span>Save</span>
            <kbd class="task-action-shortcut" aria-hidden="true">F8</kbd>
          </button>
          <button class="task-action-menu-item" type="button" data-task-action="complete" role="menuitem" aria-keyshortcuts="F9" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE73E;</span>
            <span>Complete</span>
            <kbd class="task-action-shortcut" aria-hidden="true">F9</kbd>
          </button>
          <button class="task-action-menu-item" type="button" data-task-action="clear-waiting" role="menuitem" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE823;</span>
            <span>Clear waiting</span>
          </button>
          <button class="task-action-menu-item" type="button" data-task-action="reopen" role="menuitem" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE777;</span>
            <span>Reopen</span>
          </button>
          <button class="task-action-menu-item" type="button" data-task-action="cancel" role="menuitem" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE711;</span>
            <span>Cancel task</span>
          </button>
          <div class="task-action-menu-divider" data-task-menu-divider="organize" role="separator" hidden></div>
          <button class="task-action-menu-item" type="button" data-task-action="toggle-star" role="menuitem" aria-keyshortcuts="F4" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE734;</span>
            <span class="task-action-label">Star task</span>
            <kbd class="task-action-shortcut" aria-hidden="true">F4</kbd>
          </button>
          <button class="task-action-menu-item" type="button" data-task-action="move-list" role="menuitem" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE8FD;</span>
            <span>Move to list</span>
          </button>
          <button class="task-action-menu-item" type="button" data-task-action="restore" role="menuitem" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE777;</span>
            <span>Restore</span>
          </button>
          <button class="task-action-menu-item" type="button" data-task-action="select" role="menuitem" aria-keyshortcuts="F6" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE73A;</span>
            <span class="task-action-label">Select task</span>
            <kbd class="task-action-shortcut" aria-hidden="true">F6</kbd>
          </button>
          <div class="task-action-menu-divider" data-task-menu-divider="danger" role="separator" hidden></div>
          <button class="task-action-menu-item is-danger" type="button" data-task-action="trash" role="menuitem" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE74D;</span>
            <span>Move to Trash</span>
          </button>
          <button class="task-action-menu-item is-danger" type="button" data-task-action="delete-permanently" role="menuitem" hidden>
            <span class="fluent-icon" aria-hidden="true">&#xE74D;</span>
            <span>Delete permanently</span>
          </button>
        </div>

        <div id="task-undo-toast" class="task-undo-toast" role="status" aria-live="polite" hidden>
          <span id="task-undo-message">Task moved to Trash</span>
          <button id="task-undo-button" type="button">Undo</button>
          <button id="task-undo-dismiss" class="task-undo-dismiss" type="button" aria-label="Dismiss">&times;</button>
        </div>
      </main>
    `)
  }

  function renderLookupOptions(selector, items, includeEmpty) {
    const options = []

    if (includeEmpty) {
      options.push('<option value="">None</option>')
    }

    ;(items || []).forEach(function (item) {
      options.push(`<option value="${encodeAttribute(item.code)}">${encodeText(item.name)}</option>`)
    })

    $(selector).html(options.join(''))
  }

  function renderTaskListFilterOptions(selector, items) {
    const selectedValue = $(selector).val() || ''
    const options = ['<option value="">Any</option>']

    ;(items || []).forEach(function (item) {
      options.push(`<option value="${encodeAttribute(item.code)}">${encodeText(item.name)}</option>`)
    })

    $(selector).html(options.join('')).val(selectedValue)
  }

  function renderLookups() {
    renderLookupOptions('#task-type', lookups.taskTypes, false)
    renderLookupOptions('#task-priority', lookups.taskPriorities, true)
    renderLookupOptions('#task-source', lookups.taskSources, true)
    renderLookupOptions('#editor-mode', lookups.bodyFormats, false)
    renderTaskListFilterOptions('#task-type-filter', lookups.taskTypes)
    renderTaskListFilterOptions('#task-status-filter', lookups.taskStatuses)
    renderTaskListFilterOptions('#task-priority-filter', lookups.taskPriorities)
    renderTagOptions(lookups.tags || [])
    renderTaskTagFilterOptions(lookups.tags || [])
    syncPreferenceControls()
  }

  function isGlobalTaskListScope() {
    return currentView === 'trash' || activeTaskListId == null
  }

  function getTaskListById(id) {
    const numericId = Number(id)
    return taskLists.find(function (taskList) { return taskList.id === numericId }) || null
  }

  function getEffectiveTaskListId() {
    return currentView === 'trash' ? null : activeTaskListId
  }

  function renderTaskListOptions() {
    const concreteOptions = taskLists.map(function (taskList) {
      return `<option value="${taskList.id}">${encodeText(taskList.name)}</option>`
    }).join('')
    const headerValue = currentView === 'trash' ? allTaskListsScope : currentTaskListScope()

    $('#list-picker-button').prop('disabled', currentView === 'trash')
    $('#task-list-switcher')
      .html(`<option value="${allTaskListsScope}">All lists</option>${concreteOptions}`)
      .val(headerValue)
      .prop('disabled', currentView === 'trash')
      .attr('title', currentView === 'trash' ? 'Trash always includes every list' : null)
    // A list refresh can finish after the user has chosen a different list in the editor.
    const owner = $('#task-list-owner')
    const selected = owner.val()
    const hasPendingMove = cleanFieldSnapshot && selected !== cleanFieldSnapshot.taskListId && getTaskListById(selected)
    owner.html(concreteOptions).val(hasPendingMove ? selected : String(currentTask?.taskListId || ''))
    $('#new-task-list-select, #task-list-move-destination').html(concreteOptions)
  }

  function resolveTaskListScopeFromPreference() {
    const storedScope = layoutPreference.taskListScope
    if (storedScope === allTaskListsScope) {
      activeTaskListId = null
      return
    }

    const storedList = getTaskListById(storedScope)
    if (storedList) {
      activeTaskListId = storedList.id
      return
    }

    const defaultList = taskLists.find(function (taskList) {
      return taskList.name.toLocaleLowerCase() === 'default list'
    })
    activeTaskListId = (defaultList || taskLists[0]).id
    layoutPreference.taskListScope = String(activeTaskListId)
  }

  async function loadTaskLists(options) {
    taskLists = await sendBridgeMessage('taskList.list', {})
    if (!taskLists.length) {
      throw new Error('OKF Todo could not create a task list.')
    }

    for (const scope of taskListPositions.keys()) {
      if (scope !== allTaskListsScope && !getTaskListById(scope)) {
        taskListPositions.delete(scope)
        if (previousTaskListScope === scope) previousTaskListScope = null
      }
    }

    const keepCurrentScope = options && options.keepCurrentScope
    if (!keepCurrentScope || (activeTaskListId != null && !getTaskListById(activeTaskListId))) {
      resolveTaskListScopeFromPreference()
    }
    renderTaskListOptions()
    renderTaskListManager()
    return taskLists
  }

  function currentTaskListScope() {
    return activeTaskListId == null ? allTaskListsScope : String(activeTaskListId)
  }

  function changeTaskListScope(targetId) {
    if (targetId === activeTaskListId) return
    if (currentView !== 'trash') {
      previousTaskListScope = currentTaskListScope()
      taskListPositions.set(previousTaskListScope, {
        view: currentView,
        taskId: currentTask?.id,
        search: $('#task-search').val(),
        tags: getSelectedTaskTagFilterValues(),
        type: $('#task-type-filter').val(),
        status: $('#task-status-filter').val(),
        priority: $('#task-priority-filter').val(),
        finishedExpanded: starredFinishedExpanded,
        scrollTop: $('#task-list').scrollTop()
      })
    }
    activeTaskListId = targetId
    layoutPreference.taskListScope = currentTaskListScope()
  }

  function restoreListFilters(position) {
    currentView = position?.view || 'active'
    starredFinishedExpanded = !!position?.finishedExpanded
    $('#task-search').val(position?.search || '')
    $('#task-tag-filter').val(position?.tags || []).trigger('change.select2')
    $('#task-type-filter').val(position?.type || '')
    $('#task-status-filter').val(position?.status || '')
    $('#task-priority-filter').val(position?.priority || '')
  }

  function activateTaskListScope(value) {
    if (switchingTaskList || currentView === 'trash') return
    if (value === currentTaskListScope()) {
      if (!currentTask || !revealTaskRow(currentTask.id)) focusTaskList()
      return
    }

    switchingTaskList = true
    return trackAppActivity(async function () {
      try {
        const targetId = value === allTaskListsScope ? null : Number(value)
        if (targetId != null && !getTaskListById(targetId)) {
          throw new Error('The selected task list no longer exists.')
        }
        if (!await allowContextSwitch()) return
        const position = taskListPositions.get(value) || {}
        changeTaskListScope(targetId)
        clearTaskTransitionReveal(false)
        closeTaskActionMenu()
        exitTaskSelectionMode()
        setTaskFilterPopoverOpen(false, false)
        restoreListFilters(position)
        renderTaskListOptions()
        await saveLayoutPreference()
        await loadTasks({ listPosition: position })
      } catch (error) {
        setStatus(getErrorMessage(error, 'Could not switch list'), 'error')
      } finally {
        $('#task-list-switcher').val(currentTaskListScope())
        switchingTaskList = false
      }
    })
  }

  function positionListPicker() {
    if ($('#list-picker-overlay').prop('hidden')) return
    const anchor = document.querySelector('.task-list-switcher-group').getBoundingClientRect()
    const width = Math.min(Math.max(320, anchor.width), window.innerWidth - 24)
    const left = Math.max(12, Math.min(anchor.left, window.innerWidth - width - 12))
    const top = Math.max(12, Math.min(anchor.bottom + 6, window.innerHeight - 200))
    $('.list-picker').css({ left, top, width, maxHeight: window.innerHeight - top - 12 })
  }

  function highlightListOption(option) {
    $('#list-picker-options [aria-selected="true"]').attr('aria-selected', 'false')
    if (!option) {
      $('#list-picker-query').removeAttr('aria-activedescendant')
      return
    }
    option.setAttribute('aria-selected', 'true')
    $('#list-picker-query').attr('aria-activedescendant', option.id)
    option.scrollIntoView({ block: 'nearest' })
  }

  function renderListPicker() {
    const query = $('#list-picker-query').val().trim().toLocaleLowerCase()
    const options = Array.from(document.getElementById('task-list-switcher').options)
      .filter(option => option.text.toLocaleLowerCase().includes(query))
    const active = currentTaskListScope()
    $('#list-picker-options').html(options.map(function (option) {
      const current = option.value === active
      return `
        <div role="option" id="list-option-${option.value}" data-scope="${option.value}"
            aria-selected="false"${current ? ' aria-current="true"' : ''}>
          <span class="fluent-icon" aria-hidden="true">${current ? '&#xE73E;' : ''}</span>
          <span class="list-picker-name">${encodeText(option.text)}</span>
          ${option.value === previousTaskListScope ? '<kbd>Ctrl+Tab</kbd>' : ''}
        </div>`
    }).join(''))
    $('#list-picker-empty').prop('hidden', options.length > 0)
    const highlighted = query
      ? options.find(option => option.text.toLocaleLowerCase() === query) || options[0]
      : options.find(option => option.value === active)
    highlightListOption(highlighted && document.getElementById('list-option-' + highlighted.value))
  }

  function openListPicker() {
    if (switchingTaskList || currentView === 'trash' || !taskLists.length || isApplicationModalOpen()) return
    setTaskFilterPopoverOpen(false, false)
    setTaskViewOverflowMenuOpen(false, false)
    $('#list-picker-query').val('')
    $('#list-picker-overlay').prop('hidden', false)
    positionListPicker()
    renderListPicker()
  }

  function closeListPicker() {
    $('#list-picker-overlay').prop('hidden', true)
  }

  function chooseListOption(option) {
    if (!option) return
    closeListPicker()
    // Let modal focus return before the unsaved-changes dialog can open.
    queueMicrotask(() => activateTaskListScope(option.dataset.scope))
  }

  function handleListPickerKey(event) {
    if (event.originalEvent?.isComposing) return
    const selected = document.querySelector('#list-picker-options [aria-selected="true"]')
    if (event.key === 'Enter') {
      event.preventDefault()
      if (!event.repeat) chooseListOption(selected)
    } else if (selected && (event.key === 'ArrowDown' || event.key === 'ArrowUp')) {
      event.preventDefault()
      const next = event.key === 'ArrowDown' ? selected.nextElementSibling : selected.previousElementSibling
      if (next) highlightListOption(next)
    }
  }

  function renderTaskListManager() {
    if (!$('#task-lists-manager').length) {
      return
    }

    if (!isTaskListManagerCreating && !getTaskListById(selectedTaskListManagerId)) {
      const preferredList = getTaskListById(activeTaskListId)
        || taskLists.find(function (taskList) {
          return taskList.name.toLocaleLowerCase() === 'default list'
        })
        || taskLists[0]
      selectedTaskListManagerId = preferredList ? preferredList.id : null
    }

    const totalTaskCount = taskLists.reduce(function (sum, taskList) {
      return sum + taskList.taskCount
    }, 0)
    $('#task-list-manager-summary').text(
      `${taskLists.length} ${taskLists.length === 1 ? 'list' : 'lists'} · ${totalTaskCount} ${totalTaskCount === 1 ? 'task' : 'tasks'}`)

    $('#task-lists-manager').html(taskLists.map(function (taskList) {
      const taskLabel = `${taskList.taskCount} ${taskList.taskCount === 1 ? 'task' : 'tasks'}`
      const trashLabel = taskList.trashTaskCount
        ? ` · ${taskList.trashTaskCount} in Trash`
        : ''
      const isSelected = !isTaskListManagerCreating && selectedTaskListManagerId === taskList.id
      return `
        <div class="task-list-manager-row${isSelected ? ' is-selected' : ''}" draggable="true" data-task-list-id="${taskList.id}" role="option" aria-selected="${isSelected}">
          <span class="task-list-drag-handle fluent-icon" aria-hidden="true" title="Drag to reorder">&#xE700;</span>
          <button class="task-list-manager-select" type="button" aria-label="Edit ${encodeAttribute(taskList.name)}">
            <span class="task-list-manager-name">${encodeText(taskList.name)}</span>
            <span class="task-list-manager-count" title="${encodeAttribute(taskLabel + trashLabel)}">${taskLabel}</span>
          </button>
        </div>
      `
    }).join(''))
    renderTaskListManagerDetails()
  }

  function renderTaskListManagerDetails() {
    if (isTaskListManagerCreating) {
      $('#task-list-detail-mode').text('New list')
      $('#task-list-detail-heading').text('Create a new list')
      $('#task-list-detail-name')
        .val('')
        .attr('data-original-name', '')
        .attr('placeholder', 'New list name')
      $('#task-list-detail-count').text('Create a focused home for related work.')
      $('#task-list-detail-save').text('Add list').prop('disabled', true)
      $('#task-list-detail-cancel').prop('hidden', false)
      $('#task-list-delete-guidance, #task-list-danger-zone').prop('hidden', true)
      return
    }

    const taskList = getTaskListById(selectedTaskListManagerId)
    if (!taskList) {
      return
    }

    const taskLabel = `${taskList.taskCount} ${taskList.taskCount === 1 ? 'task belongs' : 'tasks belong'} to this list`
    const trashLabel = taskList.trashTaskCount
      ? `, including ${taskList.trashTaskCount} in Trash`
      : ''
    const isFinalList = taskLists.length === 1
    $('#task-list-detail-mode').text('List details')
    $('#task-list-detail-heading').text(`Edit ${taskList.name}`)
    $('#task-list-detail-name')
      .val(taskList.name)
      .attr('data-original-name', taskList.name)
      .attr('placeholder', null)
    $('#task-list-detail-count').text(`${taskLabel}${trashLabel}.`)
    $('#task-list-detail-save').text('Save changes').prop('disabled', true)
    $('#task-list-detail-cancel').prop('hidden', true)
    $('#task-list-delete-guidance, #task-list-danger-zone').prop('hidden', false)
    $('#task-list-delete-button')
      .prop('disabled', isFinalList)
      .attr('title', isFinalList ? 'The final list cannot be deleted' : null)
    $('#task-list-danger-copy').text(
      isFinalList
        ? 'This is the final list. Create another list before deleting it.'
        : 'Deleting a list is permanent. Tasks are moved safely before the list is removed.')
  }

  function syncTaskListDetailSaveState() {
    const name = $('#task-list-detail-name').val().toString().trim()
    const originalName = $('#task-list-detail-name').attr('data-original-name') || ''
    $('#task-list-detail-save').prop(
      'disabled',
      !name || (!isTaskListManagerCreating && name === originalName))
  }

  function selectTaskListManagerList(taskListId, focusSelection) {
    const taskList = getTaskListById(taskListId)
    if (!taskList) {
      return
    }

    selectedTaskListManagerId = taskList.id
    isTaskListManagerCreating = false
    $('#task-list-manager-error').prop('hidden', true)
    renderTaskListManager()
    if (focusSelection) {
      $(`.task-list-manager-row[data-task-list-id="${taskList.id}"] .task-list-manager-select`).trigger('focus')
    }
  }

  function startTaskListCreation() {
    selectedTaskListManagerId = null
    isTaskListManagerCreating = true
    $('#task-list-manager-error').prop('hidden', true)
    $('#task-lists-manager .task-list-manager-row')
      .removeClass('is-selected')
      .attr('aria-selected', 'false')
    renderTaskListManagerDetails()
    window.setTimeout(function () {
      $('#task-list-detail-name').trigger('focus')
    }, 0)
  }

  function cancelTaskListCreation() {
    const preferredList = getTaskListById(activeTaskListId) || taskLists[0]
    if (preferredList) {
      selectTaskListManagerList(preferredList.id, true)
    }
  }

  async function renameTaskList() {
    const id = selectedTaskListManagerId
    const input = $('#task-list-detail-name')
    const name = input.val().toString().trim()
    const originalName = input.attr('data-original-name')
    if (!name || name === originalName) {
      input.val(originalName)
      syncTaskListDetailSaveState()
      return
    }

    try {
      await sendBridgeMessage('taskList.rename', { id, name })
      selectedTaskListManagerId = id
      await loadTaskLists({ keepCurrentScope: true })
      await loadTasks({ keepSelection: true })
      setStatus('List renamed', 'saved')
      $('#task-list-detail-name').trigger('focus').trigger('select')
    } catch (error) {
      input.val(originalName)
      $('#task-list-manager-error').text(getErrorMessage(error, 'Could not rename list')).prop('hidden', false)
    } finally {
      syncTaskListDetailSaveState()
    }
  }

  async function addTaskList() {
    const input = $('#task-list-detail-name')
    const name = input.val().toString().trim()
    if (!name) {
      input.trigger('focus')
      return
    }

    try {
      const created = await sendBridgeMessage('taskList.create', { name })
      $('#task-list-manager-error').prop('hidden', true)
      selectedTaskListManagerId = created.id
      isTaskListManagerCreating = false
      await loadTaskLists({ keepCurrentScope: true })
      setStatus('List added', 'saved')
      $('#task-list-detail-name').trigger('focus').trigger('select')
    } catch (error) {
      $('#task-list-manager-error').text(getErrorMessage(error, 'Could not add list')).prop('hidden', false)
    }
  }

  async function saveTaskListManagerDetails() {
    if (isTaskListManagerCreating) {
      await addTaskList()
      return
    }

    await renameTaskList()
  }

  function openTaskListDeleteDialog(taskListId) {
    const taskList = getTaskListById(taskListId)
    if (!taskList || taskLists.length <= 1) {
      return
    }

    $('#task-list-delete-overlay').attr('data-task-list-id', taskList.id)
    $('#task-list-delete-title').text(`Delete “${taskList.name}”?`)
    $('#task-list-delete-message').text(
      taskList.taskCount > 0
        ? `This list contains ${taskList.taskCount} ${taskList.taskCount === 1 ? 'task' : 'tasks'}, including ${taskList.trashTaskCount} in Trash. No task will be deleted, but every task must be moved before the list can be removed.`
        : 'This removes the list permanently. It contains no tasks.')
    const destinations = taskLists
      .filter(function (item) { return item.id !== taskList.id })
      .map(function (item) { return `<option value="${item.id}">${encodeText(item.name)}</option>` })
      .join('')
    $('#task-list-delete-destination').html(destinations)
    $('#task-list-delete-destination-field').prop('hidden', taskList.taskCount === 0)
    $('#task-list-delete-confirm').text(taskList.taskCount ? 'Move tasks and delete list' : 'Delete list')
    $('#task-list-delete-error').prop('hidden', true)
    $('#task-list-delete-overlay').prop('hidden', false)
    $('#task-list-delete-cancel').trigger('focus')
  }

  function closeTaskListDeleteDialog() {
    $('#task-list-delete-overlay').prop('hidden', true).removeAttr('data-task-list-id')
  }

  async function confirmTaskListDelete() {
    const listId = Number($('#task-list-delete-overlay').attr('data-task-list-id'))
    const taskList = getTaskListById(listId)
    if (!taskList) {
      closeTaskListDeleteDialog()
      return
    }

    const destinationListId = taskList.taskCount
      ? Number($('#task-list-delete-destination').val())
      : null
    $('#task-list-delete-confirm, #task-list-delete-cancel').prop('disabled', true)
    try {
      const result = await sendBridgeMessage('taskList.delete', {
        id: listId,
        destinationListId
      })
      closeTaskListDeleteDialog()
      if (activeTaskListId === listId) {
        activeTaskListId = result.destinationListId || taskLists.find(function (item) { return item.id !== listId }).id
        layoutPreference.taskListScope = String(activeTaskListId)
        await saveLayoutPreference()
      }
      selectedTaskListManagerId = result.destinationListId
        || (getTaskListById(activeTaskListId) ? activeTaskListId : taskLists.find(function (item) { return item.id !== listId }).id)
      isTaskListManagerCreating = false
      await loadTaskLists({ keepCurrentScope: true })
      await loadTasks({ selectFirst: true })
      setStatus(
        result.movedTaskCount
          ? `List deleted · ${result.movedTaskCount} tasks moved`
          : 'List deleted',
        'saved')
    } catch (error) {
      $('#task-list-delete-error').text(getErrorMessage(error, 'Could not delete list')).prop('hidden', false)
    } finally {
      $('#task-list-delete-confirm, #task-list-delete-cancel').prop('disabled', false)
    }
  }

  async function saveTaskListOrder() {
    const orderedIds = $('#task-lists-manager .task-list-manager-row').map(function () {
      return Number($(this).attr('data-task-list-id'))
    }).get()
    taskLists = await sendBridgeMessage('taskList.reorder', { orderedIds })
    renderTaskListOptions()
    renderTaskListManager()
    setStatus('List order saved', 'saved')
  }

  function openTaskListMoveDialog(taskIds) {
    const requestedTaskIds = Array.isArray(taskIds)
      ? taskIds.map(Number).filter(Number.isFinite)
      : Array.from(selectedTaskIds)
    const movingTasks = requestedTaskIds.map(function (taskId) {
      return tasks.find(function (task) { return task.id === taskId })
        || (currentTask && currentTask.id === taskId ? currentTask : null)
    }).filter(Boolean)
    if (!requestedTaskIds.length || movingTasks.some(function (task) { return !!task.deletedAt }) || currentView === 'trash') {
      return
    }

    const sourceListIds = new Set(movingTasks.map(function (task) { return task.taskListId }))
    const destinationLists = sourceListIds.size === 1
      ? taskLists.filter(function (taskList) { return !sourceListIds.has(taskList.id) })
      : taskLists
    if (!destinationLists.length) {
      setStatus('Create another list before moving this task', 'error')
      return
    }

    pendingTaskListMoveIds = requestedTaskIds
    $('#task-list-move-destination').html(destinationLists.map(function (taskList) {
      return `<option value="${taskList.id}">${encodeText(taskList.name)}</option>`
    }).join(''))
    const firstAlternative = destinationLists[0]
    $('#task-list-move-destination').val(String(firstAlternative.id))
    $('#task-list-move-title').text(
      requestedTaskIds.length === 1
        ? 'Move task to list'
        : `Move ${requestedTaskIds.length} selected tasks`)
    $('#task-list-move-confirm').text(requestedTaskIds.length === 1 ? 'Move task' : 'Move tasks')
    $('#task-list-move-overlay').prop('hidden', false)
    $('#task-list-move-destination').trigger('focus')
  }

  function closeTaskListMoveDialog() {
    $('#task-list-move-overlay').prop('hidden', true)
    pendingTaskListMoveIds = []
  }

  async function moveSelectedTasksToList() {
    const taskIds = pendingTaskListMoveIds.slice()
    const destinationListId = Number($('#task-list-move-destination').val())
    if (!taskIds.length || !destinationListId) {
      return
    }
    const result = await sendBridgeMessage('taskList.moveTasks', { taskIds, destinationListId })
    const shouldFollowMovedTask = taskIds.length === 1
      && currentTask
      && currentTask.id === taskIds[0]
      && activeTaskListId != null
    if (shouldFollowMovedTask) {
      changeTaskListScope(destinationListId)
      await saveLayoutPreference()
    }
    closeTaskListMoveDialog()
    exitTaskSelectionMode()
    lastTaskListMove = result
    const destination = getTaskListById(destinationListId)
    $('#task-undo-message').text(`${result.affectedCount} ${result.affectedCount === 1 ? 'task' : 'tasks'} moved to ${destination.name}`)
    $('#task-undo-toast').prop('hidden', false)
    if (trashUndoTimer) window.clearTimeout(trashUndoTimer)
    trashUndoTimer = window.setTimeout(dismissTrashUndo, 15000)
    await loadTaskLists({ keepCurrentScope: true })
    await loadTasks({ keepSelection: true })
    if (currentTask && !tasks.some(function (task) { return task.id === currentTask.id })) {
      currentTask = null
      await selectFirstAvailableTask()
    }
    setStatus(result.affectedCount === 1 ? 'Task moved' : 'Tasks moved', 'saved')
  }

  function getTaskExportScopeName() {
    if (taskExportTaskListId == null) {
      return 'All lists'
    }

    const taskList = getTaskListById(taskExportTaskListId)
    return taskList ? taskList.name : 'Current list'
  }

  function setTaskExportBusy(isBusy, busyAction) {
    $('#task-export-close-button, #task-export-cancel-button').prop('disabled', isBusy)
    $('#task-export-preset, #task-export-customize').prop('disabled', isBusy)
    const isUnavailable = isBusy
      || taskExportTaskIds.length === 0
      || getApplicableTaskExportColumns().length === 0
    $('#task-export-confirm-button')
      .prop(
        'disabled',
        isUnavailable)
      .find('span:last')
      .text(isBusy && busyAction === 'export'
        ? 'Exporting…'
        : (hasUnsavedChanges() ? 'Save and export' : 'Export Markdown'))
    $('#task-export-copy-html-button')
      .prop('disabled', isUnavailable)
      .find('span:last')
      .text(isBusy && busyAction === 'copy'
        ? 'Copying…'
        : (hasUnsavedChanges() ? 'Save and copy' : 'Copy as HTML'))
  }

  function getTaskExportSortDescription() {
    if (taskExportSortMode === taskExportSortModes.recipe) {
      const parts = getApplicableTaskExportColumns().map(function (code) {
        const column = getTaskExportColumn(code)
        const direction = taskExportSortDirections[code] === 'DESC' ? 'descending' : 'ascending'
        return `${column.label} ${direction}`
      })
      return `Export recipe: ${parts.join(', then ')}`
    }

    const option = getTaskSortOption(getCurrentTaskSortMode())
    const direction = getCurrentTaskSortDirection() === taskSortDirectionCodes.descending
      ? 'descending'
      : 'ascending'
    return `${option.label}, ${direction}`
  }

  function getTaskExportColumn(code) {
    return taskExportColumns.find(function (column) { return column.code === code }) || taskExportColumns[0]
  }

  function getTaskExportDirectionLabels(column) {
    if (column.kind === 'lookup') return ['Configured order', 'Reverse order']
    if (column.kind === 'date') return ['Earliest first', 'Latest first']
    if (column.kind === 'date-time') return ['Oldest first', 'Newest first']
    if (column.kind === 'number') return ['Lowest first', 'Highest first']
    if (column.kind === 'progress') return ['Least complete', 'Most complete']
    return ['A–Z', 'Z–A']
  }

  function getTaskExportDirectionLabel(code) {
    const labels = getTaskExportDirectionLabels(getTaskExportColumn(code))
    return taskExportSortDirections[code] === 'DESC' ? labels[1] : labels[0]
  }

  function getApplicableTaskExportColumns() {
    return taskExportSelectedColumns.filter(function (column) {
      return column !== 'LIST' || taskExportTaskListId == null
    })
  }

  function getTaskExportPreviewValue(task, code) {
    if (!task) return '—'
    switch (code) {
      case 'ID': return `#${task.id}`
      case 'TITLE': return task.title || '—'
      case 'LIST': return task.taskListName || '—'
      case 'TYPE': return task.taskTypeName || '—'
      case 'STATUS': return task.taskStatusName || '—'
      case 'PRIORITY': return task.taskPriorityName || '—'
      case 'DEADLINE': return task.deadline ? formatShortDate(task.deadline) : '—'
      case 'WAITING_FOR': return task.activeWaitingForLabel || '—'
      case 'OWNER': return task.owner || '—'
      case 'RESPONSIBLE': return task.responsible || '—'
      case 'SOURCE': return task.taskSourceName || '—'
      case 'TAGS': return (task.tags || []).join(', ') || '—'
      case 'CHECKLIST': return task.checklistCount > 0
        ? `${task.completedChecklistCount}/${task.checklistCount}`
        : '—'
      case 'UPDATED': return task.updatedAt
        ? new Date(task.updatedAt).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' })
        : '—'
      default: return '—'
    }
  }

  async function ensureTaskExportChecklistPreview() {
    if (taskExportChecklistPreviewPromise) {
      return taskExportChecklistPreviewPromise
    }

    const taskIds = taskExportTaskIds.slice()
    taskExportChecklistPreviewPromise = sendBridgeMessage(
      'task.export.checklists.get',
      { taskIds: taskIds })
      .then(function (rows) {
        taskExportChecklistItemsByTaskId = new Map(taskIds.map(function (taskId) {
          return [taskId, []]
        }))
        ;(rows || []).forEach(function (row) {
          taskExportChecklistItemsByTaskId.set(row.taskId, row.items || [])
        })
      })
      .catch(function (error) {
        taskExportChecklistPreviewPromise = null
        throw error
      })

    return taskExportChecklistPreviewPromise
  }

  function renderTaskExportPreviewCell(task, code) {
    if (code !== 'CHECKLIST_ITEMS') {
      return encodeText(getTaskExportPreviewValue(task, code))
    }

    if (!taskExportChecklistItemsByTaskId.has(task.id)) {
      return '<span class="task-export-checklist-loading">Loading…</span>'
    }

    const items = taskExportChecklistItemsByTaskId.get(task.id) || []
    if (items.length === 0) {
      return '<span class="task-export-checklist-empty">—</span>'
    }

    const expanded = taskExportExpandedChecklistTaskIds.has(task.id)
    const visibleItems = expanded ? items : items.slice(0, 3)
    const itemRows = visibleItems.map(function (item) {
      const status = item.isCompleted ? 'Done' : 'Open'
      return `
        <span class="task-export-checklist-item${item.isCompleted ? ' is-completed' : ''}">
          <strong>${status}</strong>
          <span>${encodeText(item.text)}</span>
        </span>
      `
    }).join('')
    const toggle = items.length > 3
      ? `<button class="task-export-checklist-toggle" type="button" data-task-id="${task.id}">${expanded ? 'Show fewer' : `Show all ${items.length}`}</button>`
      : ''
    return `<span class="task-export-checklist-items">${itemRows}${toggle}</span>`
  }

  function renderTaskExportFieldLibrary() {
    const isGlobal = taskExportTaskListId == null
    const query = String($('#task-export-field-search').val() || '').trim().toLocaleLowerCase()
    const availableColumns = taskExportColumns.filter(function (column) {
      return !taskExportSelectedColumns.includes(column.code)
        && (isGlobal || column.code !== 'LIST')
        && (!query || column.label.toLocaleLowerCase().includes(query))
    })

    $('#task-export-available-count').text(`${availableColumns.length} available`)
    $('#task-export-field-library-list').html(availableColumns.length === 0
      ? `<p class="task-export-field-empty">${query ? 'No fields match this search.' : 'Every field is in the export recipe.'}</p>`
      : availableColumns.map(function (column) {
          const unavailable = column.code === 'LIST' && !isGlobal
          return `
            <div class="task-export-field-row${unavailable ? ' is-unavailable' : ''}">
              <span class="task-export-field-icon fluent-icon" aria-hidden="true">${column.icon}</span>
              <span class="task-export-field-label">
                <strong>${column.label}</strong>
                ${unavailable ? '<span>All lists only</span>' : ''}
              </span>
              <button class="task-export-add-field" type="button" data-column-code="${column.code}"${unavailable ? ' disabled' : ''} aria-label="Add ${column.label} to export recipe" title="Add ${column.label}">
                <span class="fluent-icon" aria-hidden="true">&#xE710;</span>
              </button>
            </div>
          `
        }).join(''))
  }

  function renderTaskExportRecipeRows() {
    const isGlobal = taskExportTaskListId == null
    const sortByRecipe = taskExportSortMode === taskExportSortModes.recipe
    $('#task-export-recipe-list').html(taskExportSelectedColumns.map(function (code, index) {
      const column = getTaskExportColumn(code)
      const unavailable = code === 'LIST' && !isGlobal
      const labels = getTaskExportDirectionLabels(column)
      const direction = taskExportSortDirections[code] === 'DESC' ? 'DESC' : 'ASC'
      return `
        <div class="task-export-recipe-row${unavailable ? ' is-unavailable' : ''}" draggable="true" data-column-code="${code}">
          <span class="task-export-drag-grip fluent-icon" aria-hidden="true">&#xE700;</span>
          <span class="task-export-recipe-position" aria-hidden="true">${index + 1}</span>
          <span class="task-export-field-icon fluent-icon" aria-hidden="true">${column.icon}</span>
          <span class="task-export-recipe-label">
            <strong>${column.label}</strong>
            <span>${unavailable ? 'Not used in this list scope' : 'Column ' + (index + 1)}</span>
          </span>
          <select class="task-export-direction" data-column-code="${code}" aria-label="Sort direction for ${column.label}"${!sortByRecipe || unavailable ? ' disabled' : ''}>
            <option value="ASC"${direction === 'ASC' ? ' selected' : ''}>${labels[0]}</option>
            <option value="DESC"${direction === 'DESC' ? ' selected' : ''}>${labels[1]}</option>
          </select>
          <span class="task-export-recipe-move">
            <button type="button" data-task-export-move="up" data-column-code="${code}"${index === 0 ? ' disabled' : ''} aria-label="Move ${column.label} up" title="Move up">
              <span class="fluent-icon" aria-hidden="true">&#xE70E;</span>
            </button>
            <button type="button" data-task-export-move="down" data-column-code="${code}"${index === taskExportSelectedColumns.length - 1 ? ' disabled' : ''} aria-label="Move ${column.label} down" title="Move down">
              <span class="fluent-icon" aria-hidden="true">&#xE70D;</span>
            </button>
          </span>
          <button class="task-export-remove-field" type="button" data-column-code="${code}" aria-label="Remove ${column.label} from export recipe" title="Remove ${column.label}">
            <span class="fluent-icon" aria-hidden="true">&#xE711;</span>
          </button>
        </div>
      `
    }).join(''))
  }

  function renderTaskExportLivePreview() {
    const columns = getApplicableTaskExportColumns()
    const visibleTasks = currentView === 'trash' ? [] : getVisibleTasks()
    const previewTasks = visibleTasks.slice(0, 50)
    const sortSummary = taskExportSortMode === taskExportSortModes.recipe
      ? columns.map(function (code) {
          const arrow = taskExportSortDirections[code] === 'DESC' ? '↓' : '↑'
          return `${getTaskExportColumn(code).label} ${arrow}`
        }).join(' → ')
      : getTaskExportSortDescription()

    const previewCountSummary = visibleTasks.length > previewTasks.length
      ? `${previewTasks.length} of ${visibleTasks.length} tasks`
      : `${visibleTasks.length} tasks`
    $('#task-export-preview-summary').text(`${previewCountSummary} · ${sortSummary}`)
    $('#task-export-preview-table').html(columns.length === 0
      ? '<p class="task-export-preview-empty">Add a field to preview the exported table.</p>'
      : previewTasks.length === 0
        ? '<p class="task-export-preview-empty">No matching tasks to preview.</p>'
      : `
          <div class="task-export-preview-scroll">
            <table>
              <thead><tr>${columns.map(function (code) { return `<th>${encodeText(getTaskExportColumn(code).label)}</th>` }).join('')}</tr></thead>
              <tbody>${previewTasks.map(function (task) {
                return `<tr>${columns.map(function (code) {
                  const checklistClass = code === 'CHECKLIST_ITEMS' ? ' class="is-checklist-items"' : ''
                  return `<td${checklistClass}>${renderTaskExportPreviewCell(task, code)}</td>`
                }).join('')}</tr>`
              }).join('')}</tbody>
            </table>
          </div>
        `)
  }

  function renderTaskExportColumns() {
    const applicableColumns = getApplicableTaskExportColumns()
    $('#task-export-included-fields').text(`Included fields: ${applicableColumns.map(function (code) { return getTaskExportColumn(code).label }).join(', ') || 'None'}.`)
    $('#task-export-columns-summary').text(
      `${applicableColumns.length} ${applicableColumns.length === 1 ? 'field' : 'fields'} · drag to set column order`)
    $('[data-task-export-sort-mode]').each(function () {
      $(this).attr('aria-pressed', String($(this).attr('data-task-export-sort-mode') === taskExportSortMode))
    })

    $('#task-export-sort-explanation').text(taskExportSortMode === taskExportSortModes.recipe
      ? 'Rows compare field 1, then field 2, until a difference is found. Empty values remain last.'
      : `Rows keep the task queue order: ${getTaskExportSortDescription()}.`)

    renderTaskExportFieldLibrary()
    renderTaskExportRecipeRows()
    renderTaskExportLivePreview()
  }

  function queueTaskExportColumnPreferenceSave() {
    if (taskExportSelectedColumns.length === 0) {
      return
    }

    const columns = taskExportSelectedColumns.slice()
    const sortMode = taskExportSortMode
    const sortDirections = { ...taskExportSortDirections }
    taskExportColumnSavePromise = taskExportColumnSavePromise
      .then(function () {
        return sendBridgeMessage('task.export.columns.save', { columns, sortMode, sortDirections })
      })
      .catch(function (error) {
        $('#task-export-error')
          .text(getErrorMessage(error, 'Could not save the export recipe'))
          .prop('hidden', false)
      })
  }

  function updateTaskExportColumnSelection() {
    renderTaskExportColumns()
    const hasApplicableColumns = getApplicableTaskExportColumns().length > 0
    $('#task-export-error')
      .text(hasApplicableColumns ? '' : 'Select at least one column available in this list scope.')
      .prop('hidden', hasApplicableColumns)
    setTaskExportBusy(false)
    queueTaskExportColumnPreferenceSave()
  }

  function moveTaskExportColumn(code, targetIndex) {
    const currentIndex = taskExportSelectedColumns.indexOf(code)
    if (currentIndex < 0) return
    const boundedIndex = Math.max(0, Math.min(targetIndex, taskExportSelectedColumns.length - 1))
    if (boundedIndex === currentIndex) return

    taskExportSelectedColumns.splice(currentIndex, 1)
    taskExportSelectedColumns.splice(boundedIndex, 0, code)
    updateTaskExportColumnSelection()
  }

  function renderTaskExportPreview() {
    const scopeName = getTaskExportScopeName()
    const visibleTasks = currentView === 'trash' ? [] : getVisibleTasks()
    taskExportTaskIds = visibleTasks.map(function (task) { return task.id })

    $('#task-export-current-title').text(`${viewLabels[currentView]} in ${scopeName}`)
    $('#task-export-current-description').text(
      'Current search and filters, including finished tasks hidden by a collapsed group.')
    $('#task-export-current-count').text(taskExportTaskIds.length)
    renderTaskExportColumns()
    const hasApplicableColumns = getApplicableTaskExportColumns().length > 0
    $('#task-export-error')
      .text(hasApplicableColumns ? '' : 'Select at least one column available in this list scope.')
      .prop('hidden', hasApplicableColumns)
    setTaskExportBusy(false)
  }

  async function openTaskExportDialog() {
    taskExportTaskListId = activeTaskListId
    taskExportTaskIds = []
    taskExportChecklistItemsByTaskId = new Map()
    taskExportChecklistPreviewPromise = null
    taskExportExpandedChecklistTaskIds.clear()
    $('#task-export-error').text('').prop('hidden', true)
    $('#task-export-current-count').text('…')
    $('#task-export-overlay').prop('hidden', false)
    $('#task-export-confirm-button').prop('disabled', true)
    $('#task-export-customize').attr('aria-expanded', 'false').text('Customize')
    $('#task-export-composer').prop('hidden', true)
    $('#task-export-preset').val('saved').prop('disabled', true)

    try {
      const preference = await sendBridgeMessage('task.export.columns.get', {})
      taskExportSelectedColumns = (preference.columns || []).filter(function (column) {
        return taskExportColumns.some(function (availableColumn) {
          return availableColumn.code === column
        })
      })
      taskExportSortMode = preference.sortMode === taskExportSortModes.recipe
        ? taskExportSortModes.recipe
        : taskExportSortModes.currentTaskOrder
      taskExportSortDirections = taskExportColumns.reduce(function (directions, column) {
        directions[column.code] = preference.sortDirections
          && preference.sortDirections[column.code] === 'DESC'
            ? 'DESC'
            : (column.code === 'UPDATED' ? 'DESC' : 'ASC')
        return directions
      }, {})
      $('#task-export-preset').data('saved-recipe', {
        columns: taskExportSelectedColumns.slice(),
        sortMode: taskExportSortMode,
        sortDirections: { ...taskExportSortDirections }
      }).prop('disabled', false)
      renderTaskExportPreview()
      if (taskExportSelectedColumns.includes('CHECKLIST_ITEMS')) {
        await ensureTaskExportChecklistPreview()
        renderTaskExportLivePreview()
      }
      $('#task-export-preset').trigger('focus')
    } catch (error) {
      $('#task-export-error')
        .text(getErrorMessage(error, 'Could not prepare the task export'))
        .prop('hidden', false)
      setTaskExportBusy(false)
    }
  }

  function closeTaskExportDialog() {
    $('#task-export-overlay').prop('hidden', true)
    $('#task-export-error').text('').prop('hidden', true)
  }

  async function prepareTaskExportAction() {
    if (taskExportTaskIds.length === 0 || getApplicableTaskExportColumns().length === 0) {
      return false
    }

    $('#task-export-error').text('').prop('hidden', true)
    if (hasUnsavedChanges()) {
      const saved = await saveTask()
      if (!saved) {
        return false
      }

    }

    taskExportTaskListId = activeTaskListId
    renderTaskExportPreview()
    if (taskExportTaskIds.length === 0) {
      $('#task-export-error')
        .text('There are no tasks in the current results.')
        .prop('hidden', false)
      return false
    }
    if (getApplicableTaskExportColumns().length === 0) {
      $('#task-export-error')
        .text('Select at least one column available in this list scope.')
        .prop('hidden', false)
      return false
    }

    await taskExportColumnSavePromise
    return true
  }

  function getTaskExportRequest() {
    return {
      taskIds: taskExportTaskIds,
      taskListId: taskExportTaskListId,
      viewName: viewLabels[currentView],
      sortDescription: getTaskExportSortDescription(),
      columns: taskExportSelectedColumns,
      sortMode: taskExportSortMode,
      sortDirections: taskExportSortDirections
    }
  }

  async function exportTasksToMarkdown() {
    if (taskExportTaskIds.length === 0 || getApplicableTaskExportColumns().length === 0) {
      return
    }

    setTaskExportBusy(true, 'export')

    try {
      if (!await prepareTaskExportAction()) return
      setTaskExportBusy(true, 'export')

      const result = await sendBridgeMessage('task.export.markdown', getTaskExportRequest())
      if (result.cancelled) {
        setStatus('Export cancelled', 'ready')
        return
      }

      closeTaskExportDialog()
      setStatus(
        `Exported ${result.taskCount} ${result.taskCount === 1 ? 'task' : 'tasks'}`,
        'saved')
    } catch (error) {
      const message = getErrorMessage(error, 'Could not export tasks')
      $('#task-export-error').text(message).prop('hidden', false)
      setStatus(message, 'error')
    } finally {
      setTaskExportBusy(false)
    }
  }

  async function writeHtmlToClipboard(html, plainText) {
    if (!navigator.clipboard
        || typeof navigator.clipboard.write !== 'function'
        || typeof window.ClipboardItem !== 'function') {
      throw new Error('HTML clipboard access is unavailable in this WebView.')
    }

    await navigator.clipboard.write([
      new window.ClipboardItem({
        'text/html': new Blob([html], { type: 'text/html' }),
        'text/plain': new Blob([plainText], { type: 'text/plain' })
      })
    ])
  }

  async function copyTasksAsHtml() {
    if (taskExportTaskIds.length === 0 || getApplicableTaskExportColumns().length === 0) {
      return
    }

    setTaskExportBusy(true, 'copy')
    try {
      if (!await prepareTaskExportAction()) return
      setTaskExportBusy(true, 'copy')

      const result = await sendBridgeMessage('task.export.html', getTaskExportRequest())
      await writeHtmlToClipboard(result.html, result.plainText)
      closeTaskExportDialog()
      setStatus(
        `Copied ${result.taskCount} ${result.taskCount === 1 ? 'task' : 'tasks'} as HTML`,
        'saved')
    } catch (error) {
      const message = getErrorMessage(error, 'Could not copy tasks as HTML')
      $('#task-export-error').text(message).prop('hidden', false)
      setStatus(message, 'error')
    } finally {
      setTaskExportBusy(false)
    }
  }

  async function undoTaskListMove() {
    if (!lastTaskListMove || !lastTaskListMove.items.length) {
      return
    }
    const moveToUndo = lastTaskListMove
    const currentTaskMove = moveToUndo.items.length === 1
      && currentTask
      && moveToUndo.items.find(function (item) { return item.taskId === currentTask.id })
    await sendBridgeMessage('taskList.undoMove', { items: moveToUndo.items })
    if (currentTaskMove && activeTaskListId != null) {
      changeTaskListScope(currentTaskMove.originalListId)
      await saveLayoutPreference()
    }
    dismissTrashUndo()
    await loadTaskLists({ keepCurrentScope: true })
    await loadTasks({ keepSelection: true })
    setStatus('List move undone', 'saved')
  }

  function resolveConfirmationDialog(isConfirmed) {
    if (!confirmationDialogResolve) return
    const resolve = confirmationDialogResolve
    confirmationDialogResolve = null
    $('#confirmation-overlay').prop('hidden', true)
    resolve(isConfirmed)
  }

  function showConfirmationDialog(title, message, confirmText) {
    $('#confirmation-title').text(title)
    $('#confirmation-message').text(message)
    $('#confirmation-confirm-button').text(confirmText || 'Delete')
    $('#confirmation-overlay').prop('hidden', false)
    $('#confirmation-cancel-button').trigger('focus')
    return new Promise(function (resolve) {
      confirmationDialogResolve = resolve
    })
  }

  function renderRelationships(items) {
    const rows = Array.isArray(items) ? items : []
    currentRelationshipCount = rows.length
    applyTaskSectionVisibility()
    if (!rows.length) {
      $('#relationships-list').html('<span class="empty-relationships">No relationships.</span>')
      setTaskOwnedControlsEnabled(!!currentTask?.id && isTaskEditable(currentTask))
      return
    }
    $('#relationships-list').html(rows.map(function (item) {
      return `<div class="relationship-row" data-relation-id="${item.id}">
        <span class="relationship-name">${encodeText(item.relationName)}</span>
        <button class="relationship-open" type="button" data-task-id="${item.relatedTaskId}">${encodeText(item.relatedTaskTitle)}</button>
        <button class="relationship-delete secondary-button danger-button" type="button" aria-label="Remove relationship to ${encodeAttribute(item.relatedTaskTitle)}">Remove</button>
      </div>`
    }).join(''))
  }

  async function loadRelationships(taskId) {
    if (!taskId) {
      renderRelationships([])
      $('#relationship-type, #relationship-task, #relationship-add-button').prop('disabled', true)
      return
    }
    const isCurrent = beginDetailRequest('relationships', taskId)
    const result = await Promise.all([
      sendBridgeMessage('task.relation.list', { taskId }),
      sendBridgeMessage('task.relation.options', { taskId })
    ])
    if (!isCurrent()) return
    renderRelationships(result[0])
    $('#relationship-type').html(result[1].relationTypes.map(function (type) {
      return `<option value="${encodeAttribute(type.code)}">${encodeText(type.name)}</option>`
    }).join(''))
    $('#relationship-task').html('<option value="">Select task</option>' + result[1].tasks.map(function (task) {
      return `<option value="${task.id}">${encodeText(task.title)}</option>`
    }).join(''))
    setTaskOwnedControlsEnabled(isTaskEditable(currentTask))
  }

  // A response belongs to one opening of one task. Within that editor, a newer
  // request for the same section supersedes it, even when both task IDs match.
  function beginDetailRequest(section, taskId) {
    const generation = taskEditorLoadGeneration
    const request = ++detailRequests[section]
    return function isCurrent() {
      return isCurrentTaskEditor(taskId, generation) && detailRequests[section] === request
    }
  }

  async function saveDetail(section, type, payload, render, statusText, options = {}) {
    const taskId = currentTask.id
    const isCurrent = beginDetailRequest(section, taskId)
    const statusRequest = ++detailSaveGeneration
    try {
      // File reading can finish after a task switch. Send the captured task ID.
      const fields = typeof payload === 'function' ? await payload() : payload
      const items = await sendBridgeMessage(type, { taskId, ...fields })
      if (!isCurrent()) return
      await render(items)
      if (!isCurrent()) return
      if (options.refreshQueue) await loadTasks({ keepSelection: true })
      if (!isCurrent()) return
      if (options.refreshTimeline) await loadTimeline(taskId)
      if (isCurrent() && statusRequest === detailSaveGeneration) {
        setStatus(isDirty ? 'Unsaved changes' : statusText, isDirty ? 'dirty' : 'saved')
      }
    } catch (error) {
      if (isCurrent() && statusRequest === detailSaveGeneration) throw error
    }
  }

  async function addRelationship() {
    const targetTaskId = Number($('#relationship-task').val())
    if (!currentTask?.id || !targetTaskId || !canMutateCurrentTask()) return
    await saveDetail('relationships', 'task.relation.create', {
      targetTaskId,
      relationTypeCode: $('#relationship-type').val().toString()
    }, function (items) {
      renderRelationships(items)
      if (Number($('#relationship-task').val()) === targetTaskId) $('#relationship-task').val('')
    }, 'Relationship added', { refreshTimeline: true })
  }

  async function deleteRelationship(relationId) {
    if (!canMutateCurrentTask()) return
    await saveDetail('relationships', 'task.relation.delete', { relationId },
      renderRelationships, 'Relationship removed', { refreshTimeline: true })
  }

  function renderChecklist(items) {
    const checklistItems = Array.isArray(items) ? items : []
    const completedCount = checklistItems.filter(function (item) { return item.isCompleted }).length
    $('#checklist-progress').text(checklistItems.length ? `${completedCount}/${checklistItems.length}` : '')

    if (checklistItems.length === 0) {
      $('#checklist-list').html('<span class="empty-checklist">No checklist items.</span>')
      setTaskOwnedControlsEnabled(!!currentTask?.id && isTaskEditable(currentTask))
      return
    }

    $('#checklist-list').html(checklistItems.map(function (item, index) {
      return `
        <div class="checklist-row${item.isCompleted ? ' is-completed' : ''}" data-checklist-item-id="${item.id}">
          <input class="checklist-completed" type="checkbox" aria-label="Complete ${encodeAttribute(item.text)}"${item.isCompleted ? ' checked' : ''}>
          <input class="checklist-text" type="text" value="${encodeAttribute(item.text)}" aria-label="Checklist item text">
          <button class="checklist-move-up" type="button" title="Move up" aria-label="Move ${encodeAttribute(item.text)} up"${index === 0 ? ' disabled' : ''}>&uarr;</button>
          <button class="checklist-move-down" type="button" title="Move down" aria-label="Move ${encodeAttribute(item.text)} down"${index === checklistItems.length - 1 ? ' disabled' : ''}>&darr;</button>
          <button class="checklist-delete secondary-button danger-button" type="button" aria-label="Delete ${encodeAttribute(item.text)}">Delete</button>
        </div>
      `
    }).join(''))
    setTaskOwnedControlsEnabled(!!currentTask?.id && isTaskEditable(currentTask))
  }

  async function loadChecklist(taskId) {
    if (!taskId) {
      renderChecklist([])
      $('#checklist-new-text, #checklist-add-button').prop('disabled', true)
      return
    }

    const isCurrent = beginDetailRequest('checklist', taskId)
    const items = await sendBridgeMessage('task.checklist.list', { taskId })
    if (!isCurrent()) return
    renderChecklist(items)
    setTaskOwnedControlsEnabled(isTaskEditable(currentTask))
  }

  function saveChecklistChange(type, payload, statusText, refreshTimeline = false) {
    return saveDetail('checklist', type, payload, function (items) {
      renderChecklist(items)
      if (type === 'task.checklist.create' && $('#checklist-new-text').val().trim() === payload.text) {
        $('#checklist-new-text').val('')
      }
    }, statusText, { refreshQueue: true, refreshTimeline })
  }

  async function addChecklistItem() {
    if (!currentTask?.id || !canMutateCurrentTask()) return
    const text = $('#checklist-new-text').val().toString().trim()
    if (!text) {
      $('#checklist-new-text').trigger('focus')
      return
    }
    await saveChecklistChange('task.checklist.create', { text }, 'Checklist item added', true)
  }

  async function updateChecklistItem(checklistItemId, text) {
    if (!canMutateCurrentTask()) return
    if (!text.trim()) {
      await loadChecklist(currentTask.id)
      return
    }
    await saveChecklistChange('task.checklist.update', { checklistItemId, text: text.trim() }, 'Checklist item updated')
  }

  async function setChecklistItemCompleted(checklistItemId, isCompleted) {
    if (!canMutateCurrentTask()) return
    await saveChecklistChange('task.checklist.complete', { checklistItemId, isCompleted },
      isCompleted ? 'Checklist item completed' : 'Checklist item reopened', true)
  }

  async function moveChecklistItem(checklistItemId, offset) {
    if (!canMutateCurrentTask()) return
    const ids = $('#checklist-list .checklist-row').map(function () {
      return Number($(this).attr('data-checklist-item-id'))
    }).get()
    const index = ids.indexOf(checklistItemId)
    const targetIndex = index + offset
    if (index < 0 || targetIndex < 0 || targetIndex >= ids.length) return
    ;[ids[index], ids[targetIndex]] = [ids[targetIndex], ids[index]]

    await saveChecklistChange('task.checklist.reorder', { orderedChecklistItemIds: ids }, 'Checklist reordered')
  }

  async function deleteChecklistItem(checklistItemId) {
    if (!canMutateCurrentTask()) return
    await saveChecklistChange('task.checklist.delete', { checklistItemId }, 'Checklist item deleted')
  }

  function formatFileSize(size) {
    if (size < 1024) return `${size} B`
    if (size < 1024 * 1024) return `${Math.round(size / 1024)} KB`
    return `${(size / (1024 * 1024)).toFixed(1)} MB`
  }

  function renderAttachments(items) {
    if (!items || items.length === 0) {
      $('#attachment-list').html('<span class="empty-attachments">No attachments.</span>')
      setTaskOwnedControlsEnabled(!!currentTask?.id && isTaskEditable(currentTask))
      return
    }

    $('#attachment-list').html(items.map(function (item) {
      return `<div class="attachment-row">
        <button class="attachment-download-button attachment-name" type="button" data-attachment-id="${item.id}">${encodeText(item.fileName)}</button>
        <span>${formatFileSize(item.fileSize)}</span>
        <button class="attachment-delete-button secondary-button danger-button" type="button" data-attachment-id="${item.id}" aria-label="Remove ${encodeAttribute(item.fileName)}">Remove</button>
      </div>`
    }).join(''))
    setTaskOwnedControlsEnabled(!!currentTask?.id && isTaskEditable(currentTask))
  }

  async function loadAttachments(taskId) {
    if (!taskId) {
      renderAttachments([])
      return
    }
    const isCurrent = beginDetailRequest('attachments', taskId)
    const items = await sendBridgeMessage('task.attachment.list', { taskId })
    if (!isCurrent()) return
    renderAttachments(items)
  }

  function readFileAsBase64(file) {
    return new Promise(function (resolve, reject) {
      const reader = new FileReader()
      reader.onload = function () { resolve(reader.result.toString().split(',')[1] || '') }
      reader.onerror = function () { reject(new Error('Could not read the selected file.')) }
      reader.readAsDataURL(file)
    })
  }

  async function addAttachment() {
    if (!currentTask || !currentTask.id || !canMutateCurrentTask()) return
    const file = $('#attachment-file')[0].files[0]
    if (!file) return
    if (file.size > 25 * 1024 * 1024) throw new Error('Attachments cannot exceed 25 MB.')

    const taskId = currentTask.id
    const generation = taskEditorLoadGeneration
    addingAttachment = true
    $('#attachment-add-button').prop('disabled', true).text('Adding')
    try {
      await saveDetail('attachments', 'task.attachment.create', async () => ({
        fileName: file.name,
        contentType: file.type || null,
        base64Data: await readFileAsBase64(file),
        description: null
      }), function (items) {
        renderAttachments(items)
        $('#attachment-file').val('')
      }, 'Attachment added', { refreshTimeline: true })
    } finally {
      if (isCurrentTaskEditor(taskId, generation)) {
        addingAttachment = false
        $('#attachment-add-button').prop('disabled', !isTaskEditable(currentTask)).text('Add file')
      }
    }
  }

  async function downloadAttachment(attachmentId) {
    const item = await sendBridgeMessage('task.attachment.get', { attachmentId })
    const bytes = Uint8Array.from(atob(item.base64Data), function (character) { return character.charCodeAt(0) })
    const url = URL.createObjectURL(new Blob([bytes], { type: item.contentType }))
    const link = document.createElement('a')
    link.href = url
    link.download = item.fileName
    link.click()
    window.setTimeout(function () { URL.revokeObjectURL(url) }, 1000)
  }

  async function deleteAttachment(attachmentId) {
    if (!canMutateCurrentTask()) return
    await saveDetail('attachments', 'task.attachment.delete', { attachmentId },
      renderAttachments, 'Attachment removed', { refreshTimeline: true })
  }

  function renderTagOptions(values) {
    const $tags = $('#task-tags')
    if ($tags.hasClass('select2-hidden-accessible')) {
      $tags.select2('destroy')
    }

    $tags.html((values || []).map(function (value) {
      const encoded = encodeAttribute(value)
      return `<option value="${encoded}">${encodeText(value)}</option>`
    }).join(''))

    $tags.select2({
      tags: true,
      width: '100%',
      placeholder: 'Start typing a tag...',
      dropdownParent: $('.tags-field')
    })
  }

  function setTaskTags(values) {
    const $tags = $('#task-tags')
    ;(values || []).forEach(function (value) {
      if (!$tags.find('option').filter(function () { return this.value === value }).length) {
        $tags.append(new Option(value, value, false, false))
      }
    })
    $tags.val(values || []).trigger('change.select2')
  }

  function renderTaskTagFilterOptions(values, selectedValues) {
    const $filter = $('#task-tag-filter')
    const selected = selectedValues || $filter.val() || []
    if ($filter.hasClass('select2-hidden-accessible')) {
      $filter.select2('destroy')
    }

    $filter.html((values || []).map(function (value) {
      const encoded = encodeAttribute(value)
      return `<option value="${encoded}">${encodeText(value)}</option>`
    }).join(''))

    $filter.select2({
      width: '100%',
      placeholder: 'Search tags...',
      closeOnSelect: false,
      dropdownParent: $('.task-filter-popover')
    })

    const available = new Set(values || [])
    $filter.val(selected.filter(function (value) {
      return available.has(value)
    })).trigger('change.select2')
  }

  function renderLookupSettings() {
    $('#lookup-settings-groups').html(Object.keys(lookupSettingsGroups).map(function (group) {
      const count = lookupSettings && lookupSettings[group] ? lookupSettings[group].length : 0
      const countLabel = lookupSettings ? `${count} Manage` : 'Manage'
      return `<button class="lookup-group-button preference-action-row" type="button" data-lookup-group="${group}">
        <span class="preference-row-copy">
          <strong>${lookupSettingsGroups[group]}</strong>
          <span>${lookupSettingsGroupDescriptions[group]}</span>
        </span>
        <span class="preference-row-action">${countLabel}</span>
      </button>`
    }).join(''))
    setTaskOwnedControlsEnabled(!!currentTask?.id && isTaskEditable(currentTask))
  }

  async function loadLookupSettings() {
    $('#lookup-settings-groups').html('<div class="empty-lookup-settings">Loading lookup values.</div>')
    lookupSettings = await sendBridgeMessage('lookup.settings.get', {})
    renderLookupSettings()
  }

  async function backupDatabase() {
    const $button = $('#backup-database-button')
    const $buttonAction = $button.find('.preference-row-action')
    const $backupStatus = $('#backup-database-status')
    $button.prop('disabled', true)
    $buttonAction.text('Backing up...')
    $backupStatus.text('')

    try {
      const result = await sendBridgeMessage('database.backup.create', {})
      if (result.cancelled) {
        $backupStatus.text('Backup cancelled.')
        setStatus('Backup cancelled', 'ready')
        return
      }

      const fileName = String(result.filePath || '').split(/[\\/]/).pop()
      $backupStatus.text(fileName ? `Saved ${fileName}.` : 'Backup saved.')
      setStatus(fileName ? `Backup saved: ${fileName}` : 'Backup saved', 'saved')
    } catch (error) {
      $backupStatus.text(getErrorMessage(error, 'Could not back up database'))
      throw error
    } finally {
      $button.prop('disabled', false)
      $buttonAction.text('Back up')
    }
  }

  function formatDatabaseCount(value, singular, plural) {
    const count = Number(value) || 0
    return `${count} ${count === 1 ? singular : (plural || `${singular}s`)}`
  }

  function renderDatabaseStatus() {
    const totalTaskCount = Number(databaseStatus.totalTaskCount) || 0
    const sampleTaskCount = Number(databaseStatus.sampleTaskCount) || 0
    const personalTaskCount = Math.max(0, totalTaskCount - sampleTaskCount)
    const summary = sampleTaskCount > 0
      ? `${formatDatabaseCount(sampleTaskCount, 'sample task')} and ${formatDatabaseCount(personalTaskCount, 'personal task')}.`
      : totalTaskCount === 0
        ? 'Your database has no tasks. You can start clean or add sample data to explore.'
        : `${formatDatabaseCount(totalTaskCount, 'task')}. No sample data is installed. Sample data can be added only when the database has no tasks.`

    $('#database-sample-summary').text(summary)
    $('#add-sample-data-button').prop('hidden', totalTaskCount !== 0)
    $('#remove-sample-data-button').prop('hidden', sampleTaskCount === 0)
  }

  async function loadDatabaseStatus() {
    databaseStatus = await sendBridgeMessage('database.status.get', {})
    hasLoadedDatabaseStatus = true
    renderDatabaseStatus()
    return databaseStatus
  }

  function renderAutomaticBackupStatus(status, feedbackMessage) {
    if (!status) {
      return
    }

    const enabled = status.enabled !== false
    const retention = String(status.retentionCount || 14)
    $('#auto-backup-enabled').prop('checked', enabled)
    $('#auto-backup-retention').val(retention).prop('disabled', !enabled)
    $('#auto-backup-directory').text(status.effectiveDirectory || '')
    $('#auto-backup-reset-folder-button').prop('hidden', !status.isCustomDirectory)
    syncPreferenceChoiceGroup('auto-backup-retention')

    const $statusLine = $('#auto-backup-status')
    $statusLine.removeClass('is-warning')

    if (feedbackMessage) {
      $statusLine.text(feedbackMessage)
      return
    }

    if (status.lastError) {
      $statusLine.addClass('is-warning').text(status.lastError)
      return
    }

    if (!enabled) {
      $statusLine.text('Automatic backups are turned off.')
      return
    }

    if (status.lastBackupAtUtc) {
      const formattedTime = formatDateTime(status.lastBackupAtUtc)
      const fileLabel = status.lastBackupFileName ? ` (${status.lastBackupFileName})` : ''
      $statusLine.text(`Last automatic backup: ${formattedTime}${fileLabel}.`)
      return
    }

    $statusLine.text('Automatic backups are active. Daily backups are saved once your database contains tasks.')
  }

  async function loadAutomaticBackupStatus() {
    const status = await sendBridgeMessage('database.autoBackup.get', {})
    renderAutomaticBackupStatus(status)
    return status
  }

  async function saveAutomaticBackupSettings(patch, statusMessage) {
    const payload = {
      enabled: Object.prototype.hasOwnProperty.call(patch, 'enabled')
        ? Boolean(patch.enabled)
        : $('#auto-backup-enabled').prop('checked'),
      retentionCount: Object.prototype.hasOwnProperty.call(patch, 'retentionCount')
        ? Number(patch.retentionCount)
        : Number($('#auto-backup-retention').val()) || 14,
      resetToDefaultDirectory: patch.resetToDefaultDirectory === true
    }

    $('#auto-backup-enabled, #auto-backup-retention, #auto-backup-choose-folder-button, #auto-backup-reset-folder-button')
      .prop('disabled', true)
    syncPreferenceChoiceGroup('auto-backup-retention')

    try {
      const status = await sendBridgeMessage('database.autoBackup.save', payload)
      renderAutomaticBackupStatus(status)
      setStatus(statusMessage || 'Automatic backup settings saved', 'saved')
    } catch (error) {
      const message = getErrorMessage(error, 'Could not save automatic backup settings')
      $('#auto-backup-status').addClass('is-warning').text(message)
      setStatus(message, 'error')
    } finally {
      $('#auto-backup-enabled, #auto-backup-choose-folder-button, #auto-backup-reset-folder-button')
        .prop('disabled', false)
      $('#auto-backup-retention').prop('disabled', !$('#auto-backup-enabled').prop('checked'))
      syncPreferenceChoiceGroup('auto-backup-retention')
    }
  }

  async function chooseAutomaticBackupFolder() {
    const $chooseButton = $('#auto-backup-choose-folder-button')
    const $resetButton = $('#auto-backup-reset-folder-button')
    $chooseButton.prop('disabled', true).text('Choosing...')
    $resetButton.prop('disabled', true)

    try {
      const status = await sendBridgeMessage('database.autoBackup.chooseDirectory', {})
      if (status.cancelled) {
        renderAutomaticBackupStatus(status, 'Folder selection cancelled.')
        setStatus('Folder selection cancelled', 'ready')
        return
      }

      renderAutomaticBackupStatus(status)
      setStatus('Automatic backup folder updated', 'saved')
    } catch (error) {
      const message = getErrorMessage(error, 'Could not change automatic backup folder')
      $('#auto-backup-status').addClass('is-warning').text(message)
      setStatus(message, 'error')
    } finally {
      $chooseButton.prop('disabled', false).text('Change folder')
      $resetButton.prop('disabled', false)
    }
  }

  function setSampleDataCreationBusy(isBusy) {
    const $buttons = $('#add-sample-data-button, #first-run-sample-button')
    $('#first-run-new-task-button, #first-run-skip-button').prop('disabled', isBusy)
    $buttons
      .prop('disabled', isBusy)
      .attr('aria-busy', isBusy ? 'true' : null)
    $buttons.find('.button-spinner').prop('hidden', !isBusy)
    $('#add-sample-data-button .sample-data-action-label')
      .text(isBusy ? 'Adding...' : 'Add samples')
    $('#first-run-sample-button .sample-data-action-label')
      .text(isBusy ? 'Adding sample data...' : 'Explore with sample data')
  }

  async function addSampleData() {
    setSampleDataCreationBusy(true)
    $('#sample-data-status').text('')

    try {
      await sendBridgeMessage('database.sample.create', {})
      await loadDatabaseStatus()
      await loadTaskLists()
      lookups = await sendBridgeMessage('task.lookups.get', {})
      renderLookups()
      await loadTasks({ selectFirst: true })
      $('#sample-data-status').text('Sample data added. Remove it anytime from Settings → Sample data; your own tasks will be left alone.')
      setStatus('Sample data added', 'saved')
    } finally {
      setSampleDataCreationBusy(false)
    }
  }

  async function removeSampleData() {
    const sampleTaskCount = Number(databaseStatus.sampleTaskCount) || 0
    if (sampleTaskCount === 0) {
      return
    }

    const confirmed = await showConfirmationDialog(
      `Remove ${formatDatabaseCount(sampleTaskCount, 'sample task')}?`,
      'This permanently deletes the marked sample tasks and their attachments, comments, checklists, relationships, and Timeline entries. Tasks you created yourself are not affected, even if you gave them a sample-data tag. Changes made directly to sample tasks will be lost.',
      'Remove sample data')
    if (!confirmed) {
      return
    }

    const $button = $('#remove-sample-data-button')
    const $action = $button.find('.preference-row-action')
    $button.prop('disabled', true)
    $action.text('Removing...')
    $('#sample-data-status').text('')

    try {
      const result = await sendBridgeMessage('database.sample.remove', {})
      currentTask = null
      await loadDatabaseStatus()
      await loadTaskLists()
      lookups = await sendBridgeMessage('task.lookups.get', {})
      renderLookups()
      await loadTasks({ selectFirst: true })
      $('#sample-data-status').text(`${formatDatabaseCount(result.removedTaskCount, 'sample task')} removed. Your personal tasks were preserved.`)
      setStatus('Sample data removed', 'saved')
    } finally {
      $button.prop('disabled', false)
      $action.text('Remove samples')
    }
  }

  function showDatabaseRestart(result, operationLabel) {
    const sourceName = result.sourceFileName ? ` from ${result.sourceFileName}` : ''
    $('#database-restart-message').text(`${operationLabel}${sourceName} is prepared. The selected source file was not changed.`)
    $('#database-restart-target').text(result.targetPath || 'okf-todo.db')
    $('#database-restart-backup').text(result.safetyBackupPath || 'A dated safety backup')
    $('#settings-overlay').prop('hidden', true)
    $('#database-restart-overlay').prop('hidden', false)
    $('#database-close-application-button').trigger('focus')
  }

  async function restoreDatabase() {
    const $button = $('#restore-database-button')
    const $action = $button.find('.preference-row-action')
    $button.prop('disabled', true)
    $action.text('Checking...')
    $('#backup-database-status').text('')

    try {
      const result = await sendBridgeMessage('database.restore.prepare', {})
      if (result.cancelled) {
        $('#backup-database-status').text('Restore cancelled. No files were changed.')
        return
      }

      showDatabaseRestart(result, 'The restored database')
    } catch (error) {
      $('#backup-database-status').text(getErrorMessage(error, 'Could not prepare database restore'))
      throw error
    } finally {
      $button.prop('disabled', false)
      $action.text('Restore')
    }
  }

  function openDatabaseResetDialog(mode) {
    pendingDatabaseResetMode = mode
    const modeLabel = mode === 'SAMPLE'
      ? 'The replacement database will contain the standard sample tasks.'
      : 'The replacement database will be empty and ready for your first task.'
    const scope = [
      formatDatabaseCount(databaseStatus.totalTaskCount, 'task'),
      formatDatabaseCount(databaseStatus.attachmentCount, 'attachment'),
      formatDatabaseCount(databaseStatus.commentCount, 'comment'),
      formatDatabaseCount(databaseStatus.checklistItemCount, 'checklist item'),
      formatDatabaseCount(databaseStatus.relationshipCount, 'relationship')
    ].join(', ')

    $('#database-reset-scope').text(`You are about to remove ${scope}. ${modeLabel}`)
    $('#database-reset-confirmation').val('')
    $('#database-reset-error').prop('hidden', true).text('')
    $('#database-reset-confirm-button').prop('disabled', true)
    $('#database-reset-overlay').prop('hidden', false)
    $('#database-reset-confirmation').trigger('focus')
  }

  function closeDatabaseResetDialog() {
    pendingDatabaseResetMode = null
    $('#database-reset-overlay').prop('hidden', true)
    $('#database-reset-confirmation').val('')
  }

  function isDatabaseResetConfirmationValid(value) {
    return String(value || '').trim().toUpperCase() === 'RESET DATABASE'
  }

  async function confirmDatabaseReset() {
    const confirmation = $('#database-reset-confirmation').val()
    if (!isDatabaseResetConfirmationValid(confirmation) || !pendingDatabaseResetMode) {
      return
    }

    const mode = pendingDatabaseResetMode
    const $button = $('#database-reset-confirm-button')
    $button.prop('disabled', true).text('Preparing reset...')
    $('#database-reset-cancel-button').prop('disabled', true)
    $('#database-reset-error').prop('hidden', true).text('')

    try {
      const result = await sendBridgeMessage('database.reset.prepare', {
        mode,
        confirmation
      })
      closeDatabaseResetDialog()
      showDatabaseRestart(result, mode === 'SAMPLE' ? 'The sample database' : 'The empty database')
    } catch (error) {
      $('#database-reset-error')
        .text(getErrorMessage(error, 'Could not prepare database reset'))
        .prop('hidden', false)
      throw error
    } finally {
      $button.text('Reset database')
      $('#database-reset-cancel-button').prop('disabled', false)
      $('#database-reset-confirmation').trigger('input')
    }
  }

  function renderTagSettingsCount() {
    $('#tag-settings-count').text(tagSettings ? tagSettings.length : '')
  }

  async function loadTagSettings() {
    $('#tag-settings-count').text('...')
    tagSettings = await sendBridgeMessage('tag.settings.list', {})
    renderTagSettingsCount()
  }

  function findTagSetting(tagId) {
    return (tagSettings || []).find(function (tag) {
      return tag.id === tagId
    }) || null
  }

  function renderTagList() {
    const items = tagSettings || []
    if (items.length === 0) {
      $('#tag-list-items').html('<div class="empty-lookup-settings">No tags.</div>')
      return
    }

    $('#tag-list-items').html(items.map(function (tag) {
      const usageText = tag.usageCount === 1 ? '1 task' : `${tag.usageCount} tasks`
      return `
        <article class="tag-list-row">
          <span class="tag-list-value">${encodeText(tag.value)}</span>
          <span class="lookup-state-pill">${usageText}</span>
          <button class="tag-list-edit-button secondary-button" type="button" data-tag-id="${tag.id}">Edit</button>
        </article>
      `
    }).join(''))
  }

  async function openTagList() {
    if (!tagSettings) {
      await loadTagSettings()
    }

    renderTagList()
    $('#tag-list-overlay').prop('hidden', false)
    $('#tag-list-close-button').trigger('focus')
  }

  function closeTagList() {
    $('#tag-list-overlay').prop('hidden', true)
    $('#tag-settings-button').trigger('focus')
  }

  function openTagEdit(tagId) {
    editingTagId = tagId
    const tag = findTagSetting(tagId)
    if (!tag) {
      return
    }

    const mergeTargets = (tagSettings || []).filter(function (candidate) {
      return candidate.id !== tag.id
    })
    const usageText = tag.usageCount === 1
      ? 'Used by 1 task.'
      : `Used by ${tag.usageCount} tasks.`

    $('#tag-edit-value').val(tag.value).removeClass('is-invalid')
    $('#tag-edit-usage').text(usageText)
    $('#tag-merge-target').html(
      '<option value="">Select tag</option>'
      + mergeTargets.map(function (candidate) {
        return `<option value="${candidate.id}">${encodeText(candidate.value)}</option>`
      }).join(''))
    $('#tag-edit-delete-button').prop('hidden', tag.usageCount !== 0).prop('disabled', false)
    $('#tag-edit-merge-button').prop('disabled', mergeTargets.length === 0)
    $('#tag-edit-save-button, #tag-edit-cancel-button').prop('disabled', false)
    $('#tag-edit-error').text('').prop('hidden', true)
    $('#tag-edit-overlay').prop('hidden', false)
    const input = $('#tag-edit-value')[0]
    input.focus()
    input.select()
  }

  function closeTagEdit() {
    $('#tag-edit-overlay').prop('hidden', true)
    editingTagId = null
    $('#tag-list-close-button').trigger('focus')
  }

  function replaceTagValue(values, oldValue, newValue) {
    const normalizedOld = String(oldValue || '').toLocaleLowerCase()
    const replaced = (values || []).map(function (value) {
      return String(value).toLocaleLowerCase() === normalizedOld ? newValue : value
    }).filter(Boolean)

    return replaced.filter(function (value, index) {
      return replaced.findIndex(function (candidate) {
        return String(candidate).toLocaleLowerCase() === String(value).toLocaleLowerCase()
      }) === index
    }).sort(function (left, right) {
      return String(left).localeCompare(String(right), undefined, { sensitivity: 'base' })
    })
  }

  async function refreshTagDependentUi(oldValue, newValue) {
    const wasDirty = isDirty
    const selectedTags = currentTask
      ? ($('#task-tags').val() || currentTask.tags || [])
      : []
    const currentTaskWasAffected = selectedTags.some(function (value) {
      return String(value).toLocaleLowerCase() === String(oldValue || '').toLocaleLowerCase()
    })
    const nextSelectedTags = replaceTagValue(selectedTags, oldValue, newValue)
    const nextFilterTags = replaceTagValue($('#task-tag-filter').val() || [], oldValue, newValue)

    lookups = await sendBridgeMessage('task.lookups.get', {})
    renderTagOptions(lookups.tags || [])
    renderTaskTagFilterOptions(lookups.tags || [], nextFilterTags)

    if (currentTask) {
      currentTask.tags = nextSelectedTags
      setTaskTags(nextSelectedTags)
      if (cleanFieldSnapshot) {
        cleanFieldSnapshot.tags = replaceTagValue(cleanFieldSnapshot.tags, oldValue, newValue)
      }
      if (cleanTaskSnapshot) {
        cleanTaskSnapshot.tags = replaceTagValue(cleanTaskSnapshot.tags, oldValue, newValue)
      }
      isDirty = wasDirty
    }

    await loadTasks({ keepSelection: true })
    if (currentTaskWasAffected && currentTask && currentTask.id) {
      await loadTimeline(currentTask.id)
    }
  }

  async function saveTagEdit() {
    const tag = findTagSetting(editingTagId)
    const value = $('#tag-edit-value').val().toString().trim()
    if (!tag || !value) {
      $('#tag-edit-value').addClass('is-invalid').trigger('focus')
      $('#tag-edit-error').text('Tag value is required.').prop('hidden', false)
      return
    }

    $('#tag-edit-save-button, #tag-edit-delete-button, #tag-edit-merge-button, #tag-edit-cancel-button').prop('disabled', true)
    try {
      tagSettings = await sendBridgeMessage('tag.settings.rename', {
        tagId: tag.id,
        value
      })
      await refreshTagDependentUi(tag.value, value)
      renderTagSettingsCount()
      renderTagList()
      closeTagEdit()
      setStatus('Tag renamed', 'saved')
    } finally {
      $('#tag-edit-save-button, #tag-edit-delete-button, #tag-edit-merge-button, #tag-edit-cancel-button').prop('disabled', false)
    }
  }

  async function deleteTagEdit() {
    const tag = findTagSetting(editingTagId)
    if (!tag || tag.usageCount !== 0) {
      return
    }

    if (!await showConfirmationDialog('Delete tag?', `Delete “${tag.value}”? This cannot be undone.`, 'Delete tag')) {
      return
    }

    tagSettings = await sendBridgeMessage('tag.settings.delete', { tagId: tag.id })
    await refreshTagDependentUi(tag.value, null)
    renderTagSettingsCount()
    renderTagList()
    closeTagEdit()
    setStatus('Tag deleted', 'saved')
  }

  async function mergeTagEdit() {
    const source = findTagSetting(editingTagId)
    const targetTagId = Number($('#tag-merge-target').val())
    const target = findTagSetting(targetTagId)
    if (!source || !target) {
      $('#tag-merge-target').addClass('is-invalid').trigger('focus')
      $('#tag-edit-error').text('Select a target tag.').prop('hidden', false)
      return
    }

    const message = `Move ${source.usageCount} task association${source.usageCount === 1 ? '' : 's'} from “${source.value}” to “${target.value}” and delete “${source.value}”?`
    if (!await showConfirmationDialog('Merge tags?', message, 'Merge tags')) {
      return
    }

    $('#tag-edit-save-button, #tag-edit-delete-button, #tag-edit-merge-button, #tag-edit-cancel-button').prop('disabled', true)
    try {
      tagSettings = await sendBridgeMessage('tag.settings.merge', {
        sourceTagId: source.id,
        targetTagId: target.id
      })
      await refreshTagDependentUi(source.value, target.value)
      renderTagSettingsCount()
      renderTagList()
      closeTagEdit()
      setStatus('Tags merged', 'saved')
    } finally {
      $('#tag-edit-save-button, #tag-edit-delete-button, #tag-edit-merge-button, #tag-edit-cancel-button').prop('disabled', false)
    }
  }

  function getActiveLookupItems() {
    return lookupSettings && lookupSettings[activeLookupSettingsGroup]
      ? lookupSettings[activeLookupSettingsGroup]
      : []
  }

  function findActiveLookupItem(code) {
    return getActiveLookupItems().find(function (item) {
      return item.code === code
    }) || null
  }

  function renderLookupList() {
    $('#lookup-list-title').text(lookupSettingsGroups[activeLookupSettingsGroup])
    const isReadOnlyGroup = activeLookupSettingsGroup === 'bodyFormats' || activeLookupSettingsGroup === 'taskLogTypes'
    $('#lookup-list-new-button').text(`New ${lookupSettingsGroupNouns[activeLookupSettingsGroup]}`).prop('hidden', isReadOnlyGroup)

    const items = getActiveLookupItems()
    if (items.length === 0) {
      $('#lookup-list-items').html('<div class="empty-lookup-settings">No lookup values.</div>')
      return
    }

    $('#lookup-list-items').html(items.map(function (item, index) {
      const backgroundColor = getColorInputValue(item.backgroundColor, '#6b7280')
      const foregroundColor = getColorInputValue(item.foregroundColor, '#ffffff')
      const activeText = item.isActive ? 'Active' : 'Inactive'
      const selectedText = item.isSelected ? '<span class="lookup-state-pill">Default</span>' : ''
      const systemText = item.isSystem ? '<span class="lookup-state-pill">System</span>' : ''
      const readOnlyText = item.isReadOnly ? '<span class="lookup-state-pill">Read only</span>' : ''
      const usedText = !item.canDelete && !item.isSystem ? '<span class="lookup-state-pill">Used</span>' : ''
      const encodedCode = encodeAttribute(item.code)
      const encodedName = encodeAttribute(item.name)

      return `
        <article class="lookup-list-row">
          <div class="lookup-list-main">
            <span class="lookup-preview">${renderBadge(item.name, backgroundColor, foregroundColor)}</span>
            <span class="lookup-code">${encodeText(item.code)}</span>
            <span class="lookup-list-description">${encodeText(item.description || '')}</span>
          </div>
          <div class="lookup-list-meta">
            <span>${activeText}</span>
            ${selectedText}
            ${systemText}
            ${readOnlyText}
            ${usedText}
          </div>
          <button class="lookup-list-edit-button secondary-button" type="button" data-code="${encodedCode}">${item.isReadOnly ? 'View' : 'Edit'}</button>
          <div class="lookup-list-order" aria-label="Order ${encodedName}">
            <button class="lookup-reorder-button" type="button" data-code="${encodedCode}" data-direction="up" title="Move up" aria-label="Move ${encodedName} up"${item.isReadOnly || index === 0 ? ' disabled' : ''}>&uarr;</button>
            <button class="lookup-reorder-button" type="button" data-code="${encodedCode}" data-direction="down" title="Move down" aria-label="Move ${encodedName} down"${item.isReadOnly || index === items.length - 1 ? ' disabled' : ''}>&darr;</button>
          </div>
        </article>
      `
    }).join(''))
  }

  async function reorderLookupItem(code, direction) {
    const items = getActiveLookupItems()
    const currentIndex = items.findIndex(function (item) {
      return item.code === code
    })
    const offset = direction === 'up' ? -1 : 1
    const nextIndex = currentIndex + offset

    if (currentIndex < 0 || nextIndex < 0 || nextIndex >= items.length) {
      return
    }

    const orderedCodes = items.map(function (item) {
      return item.code
    })
    const movedCode = orderedCodes[currentIndex]
    orderedCodes[currentIndex] = orderedCodes[nextIndex]
    orderedCodes[nextIndex] = movedCode

    $('.lookup-reorder-button').prop('disabled', true)
    setStatus('Saving lookup order', 'ready')

    try {
      lookupSettings = await sendBridgeMessage('lookup.settings.reorder', {
        group: activeLookupSettingsGroup,
        orderedCodes
      })

      renderLookupSettings()
      renderLookupList()
      await refreshLookupDependentUi()
      setStatus('Lookup order saved', 'saved')
      window.setTimeout(function () {
        $('#lookup-list-items .lookup-reorder-button')
          .filter(function () {
            return $(this).attr('data-code') === code && $(this).attr('data-direction') === direction
          })
          .trigger('focus')
      }, 0)
    } catch (error) {
      renderLookupList()
      setStatus(getErrorMessage(error, 'Could not save lookup order'), 'error')
    }
  }

  async function openLookupList(group) {
    activeLookupSettingsGroup = group
    if (!lookupSettings) {
      lookupSettings = await sendBridgeMessage('lookup.settings.get', {})
      renderLookupSettings()
    }

    renderLookupList()
    $('#lookup-list-overlay').prop('hidden', false)
    $('#lookup-list-new-button').trigger('focus')
  }

  function closeLookupList() {
    $('#lookup-list-overlay').prop('hidden', true)
    $('#lookup-settings-groups [data-lookup-group="' + activeLookupSettingsGroup + '"]').trigger('focus')
  }

  const lookupColorFamilies = [
    ['Grey', ['#f3f4f6', '#e5e7eb', '#6b7280', '#374151']],
    ['Slate', ['#f1f5f9', '#cbd5e1', '#64748b', '#334155']],
    ['Blue', ['#eff6ff', '#bfdbfe', '#3b82f6', '#1e40af']],
    ['Sky', ['#f0f9ff', '#bae6fd', '#0ea5e9', '#075985']],
    ['Cyan', ['#ecfeff', '#a5f3fc', '#06b6d4', '#155e75']],
    ['Teal', ['#f0fdfa', '#99f6e4', '#14b8a6', '#115e59']],
    ['Green', ['#f0fdf4', '#bbf7d0', '#22c55e', '#166534']],
    ['Lime', ['#f7fee7', '#d9f99d', '#84cc16', '#3f6212']],
    ['Yellow', ['#fefce8', '#fef08a', '#eab308', '#854d0e']],
    ['Amber', ['#fffbeb', '#fde68a', '#f59e0b', '#92400e']],
    ['Orange', ['#fff7ed', '#fed7aa', '#f97316', '#9a3412']],
    ['Coral', ['#fef2f2', '#fecaca', '#ef4444', '#991b1b']],
    ['Rose', ['#fff1f2', '#fecdd3', '#f43f5e', '#9f1239']],
    ['Pink', ['#fdf2f8', '#fbcfe8', '#ec4899', '#9d174d']],
    ['Purple', ['#faf5ff', '#e9d5ff', '#a855f7', '#6b21a8']],
    ['Lavender', ['#f5f3ff', '#ddd6fe', '#8b5cf6', '#5b21b6']]
  ]
  const lookupColorSwatches = ['Pale ', '', 'Strong ', 'Dark '].flatMap(function (shade, index) {
    return lookupColorFamilies.map(function (family) { return [shade + family[0], family[1][index]] })
  })
  lookupColorSwatches.push(['White', '#ffffff'])
  let lookupColorState = null

  function getAutomaticLookupTextColor(background) {
    function luminance(hex) {
      const channels = hex.slice(1).match(/../g).map(function (part) {
        const value = parseInt(part, 16) / 255
        return value <= 0.04045 ? value / 12.92 : Math.pow((value + 0.055) / 1.055, 2.4)
      })
      return channels[0] * 0.2126 + channels[1] * 0.7152 + channels[2] * 0.0722
    }
    const value = luminance(background)
    const dark = luminance('#202124')
    const darkContrast = (Math.max(value, dark) + 0.05) / (Math.min(value, dark) + 0.05)
    const lightContrast = 1.05 / (value + 0.05)
    return darkContrast >= lightContrast ? '#202124' : '#ffffff'
  }

  function renderLookupSwatches(name, color, isReadOnly, selected) {
    const swatches = lookupColorSwatches.slice()
    if (!swatches.some(function (swatch) { return swatch[1] === color })) {
      swatches.push(['Current color', color])
    }
    return swatches.map(function (swatch) {
      return `<label class="lookup-swatch" title="${swatch[0]} (${swatch[1]})">
        <input type="radio" name="${name}" value="${swatch[1]}" aria-label="${swatch[0]}" ${swatch[1] === selected ? 'checked' : ''} ${isReadOnly ? 'disabled' : ''}>
        <span class="lookup-swatch-sample" style="--swatch-color: ${swatch[1]}; --swatch-text: ${getAutomaticLookupTextColor(swatch[1])}" aria-hidden="true"><span>✓</span></span>
        ${swatch[0] === 'Current color' || swatch[0] === 'White' ? `<small>${swatch[0]}</small>` : ''}
      </label>`
    }).join('')
  }

  function renderLookupColorPicker(item, isReadOnly) {
    const background = getColorInputValue(item && item.backgroundColor, '#e5e7eb').toLowerCase()
    const foreground = getColorInputValue(item && item.foregroundColor, '#202124').toLowerCase()
    lookupColorState = { mode: item ? 'color' : 'auto', foreground }
    $('#lookup-background-swatches').html(renderLookupSwatches('lookup-background', background, isReadOnly, background))
    $('#lookup-text-choices').html(`
      <label class="lookup-text-choice"><input type="radio" name="lookup-text" value="auto" ${!item ? 'checked' : ''} ${isReadOnly ? 'disabled' : ''}><span>Automatic</span></label>
      <div class="lookup-swatch-grid lookup-text-swatches">${renderLookupSwatches('lookup-text', foreground, isReadOnly, item ? foreground : null)}</div>`)
    $('#lookup-edit-background-color').val(background)
    syncLookupTextColor()
  }

  function syncLookupTextColor() {
    const background = $('#lookup-edit-background-color').val().toString()
    const foreground = lookupColorState.mode === 'auto'
      ? getAutomaticLookupTextColor(background) : lookupColorState.foreground
    $('#lookup-edit-foreground-color').val(foreground)
    updateLookupEditPreview()
  }

  function getShippedLookupColors() {
    const defaults = lookupSettings && lookupSettings.shippedColors
      ? lookupSettings.shippedColors[activeLookupSettingsGroup] || [] : []
    return defaults.find(function (item) { return item.code === editingLookupCode }) || null
  }

  function resetLookupColors() {
    const item = editingLookupCode ? findActiveLookupItem(editingLookupCode) : null
    const defaults = getShippedLookupColors()
    if (!item || item.isReadOnly || !defaults) return
    renderLookupColorPicker(defaults, false)
    // These samples come from the shipped configuration, not the currently saved value.
    $('#lookup-background-swatches small, #lookup-text-choices small').each(function () {
      if ($(this).text() === 'Current color') $(this).text('Standard color')
    })
    $('#lookup-background-swatches input, #lookup-text-choices input').each(function () {
      if ($(this).attr('aria-label') === 'Current color') {
        $(this).attr('aria-label', 'Standard color')
        $(this).closest('label').attr('title', `Standard color (${this.value})`)
      }
    })
  }

  function openLookupEdit(code) {
    editingLookupCode = code || null
    const item = editingLookupCode ? findActiveLookupItem(editingLookupCode) : null
    const isReadOnly = !!(item && item.isReadOnly)

    $('#lookup-edit-title').text(editingLookupCode
      ? `Edit ${lookupSettingsGroupNouns[activeLookupSettingsGroup]}`
      : `New ${lookupSettingsGroupNouns[activeLookupSettingsGroup]}`)
    $('#lookup-edit-code')
      .val(item ? item.code : '')
      .prop('disabled', !!item)
      .removeClass('is-invalid')
    $('#lookup-edit-name').val(item ? item.name : '').prop('disabled', isReadOnly).removeClass('is-invalid')
    $('#lookup-edit-description').val(item && item.description ? item.description : '').prop('disabled', isReadOnly)
    $('#lookup-edit-is-active')
      .prop('checked', item ? item.isActive : true)
      .prop('disabled', isReadOnly || !!(item && activeLookupSettingsGroup === 'taskStatuses' && item.isSystem))
    $('#lookup-edit-is-selected').prop('checked', item ? item.isSelected : false).prop('disabled', isReadOnly)
    renderLookupColorPicker(item, isReadOnly)
    $('#lookup-reset-colors-button').prop('hidden', isReadOnly || !getShippedLookupColors())
    $('#lookup-edit-error').prop('hidden', true).text('')
    $('#lookup-edit-delete-button')
      .prop('hidden', !(item && item.canDelete))
      .prop('disabled', false)
    $('#lookup-edit-save-button').prop('hidden', isReadOnly).prop('disabled', false)
    $('#lookup-edit-cancel-button').prop('disabled', false).text(isReadOnly ? 'Close' : 'Cancel')
    updateLookupEditPreview()

    $('#lookup-edit-overlay').prop('hidden', false)
    const field = editingLookupCode ? $('#lookup-edit-name')[0] : $('#lookup-edit-code')[0]
    field.focus()
    field.select()
  }

  function closeLookupEdit() {
    $('#lookup-edit-overlay').prop('hidden', true)
    $('#lookup-list-new-button').trigger('focus')
  }

  function updateLookupEditPreview() {
    const label = $('#lookup-edit-name').val().toString().trim()
      || $('#lookup-edit-code').val().toString().trim()
      || 'Preview'
    $('#lookup-edit-preview').html(renderBadge(
      label,
      $('#lookup-edit-background-color').val().toString(),
      $('#lookup-edit-foreground-color').val().toString()))
  }

  function getSupportedBodyFormatCode(code) {
    const normalizedCode = (code || 'HTML').toString().trim().toUpperCase()
    const bodyFormats = lookups && lookups.bodyFormats ? lookups.bodyFormats : []

    if (bodyFormats.some(function (format) { return format.code === normalizedCode })) {
      return normalizedCode
    }

    const htmlFormat = bodyFormats.find(function (format) {
      return format.code === 'HTML'
    })

    return htmlFormat ? htmlFormat.code : (bodyFormats[0] ? bodyFormats[0].code : 'HTML')
  }

  function getNextLookupSortOrder() {
    return getActiveLookupItems().reduce(function (maxSort, current) {
      return Math.max(maxSort, Number(current.sortOrder) || 0)
    }, 0) + 10
  }

  function getSupportedMarkdownEditType(value) {
    return String(value || '').toUpperCase() === 'WYSIWYG' ? 'WYSIWYG' : 'MARKDOWN'
  }

  function getSupportedEditorHeight(value) {
    const height = Math.round(Number(value))
    if (!Number.isFinite(height)) {
      return defaultEditorHeight
    }

    return Math.min(maximumEditorHeight, Math.max(minimumEditorHeight, height))
  }

  function syncEditorHeightControls() {
    $('#editor-height-resizer')
      .attr('aria-valuenow', preferredEditorHeight)
      .attr('aria-valuetext', `${preferredEditorHeight} pixels`)
  }

  function setEditorHeightControlEnabled(enabled) {
    if (!enabled && editorHeightDragState) {
      cancelEditorHeightResize()
    }

    $('#editor-height-resizer')
      .prop('hidden', !enabled)
      .attr('aria-disabled', String(!enabled))
      .attr('tabindex', enabled ? '0' : '-1')
  }

  async function loadEditorPreference() {
    const preference = await sendBridgeMessage('editor.preference.get', {})
    preferredBodyFormatCode = getSupportedBodyFormatCode(preference.bodyFormatCode)
    preferredMarkdownEditType = getSupportedMarkdownEditType(preference.markdownEditType)
    preferredEditorHeight = getSupportedEditorHeight(preference.editorHeight)
    $('#editor-mode').val(preferredBodyFormatCode)
    $('#editor-mode').prop('disabled', false)
    syncEditorHeightControls()
    syncPreferenceControls()
  }

  function saveEditorPreference(bodyFormatCode, markdownEditType, editorHeight) {
    preferredBodyFormatCode = getSupportedBodyFormatCode(bodyFormatCode || preferredBodyFormatCode)
    preferredMarkdownEditType = getSupportedMarkdownEditType(markdownEditType || preferredMarkdownEditType)
    preferredEditorHeight = getSupportedEditorHeight(editorHeight == null ? preferredEditorHeight : editorHeight)

    return sendBridgeMessage('editor.preference.save', {
      bodyFormatCode: preferredBodyFormatCode,
      markdownEditType: preferredMarkdownEditType,
      editorHeight: preferredEditorHeight
    })
  }

  function saveMarkdownEditTypePreference(markdownEditType) {
    const nextMarkdownEditType = getSupportedMarkdownEditType(markdownEditType)
    if (nextMarkdownEditType === preferredMarkdownEditType) {
      return Promise.resolve()
    }

    preferredMarkdownEditType = nextMarkdownEditType

    return sendBridgeMessage('editor.preference.save', {
      bodyFormatCode: preferredBodyFormatCode,
      markdownEditType: preferredMarkdownEditType,
      editorHeight: preferredEditorHeight
    })
  }

  function applyEditorHeightPreference() {
    syncEditorHeightControls()

    if (!window.Editor || typeof window.Editor.setHeight !== 'function' || !isEditorReady) {
      return
    }

    window.Editor.setHeight(preferredEditorHeight)
  }

  function previewEditorHeightPreference(value) {
    preferredEditorHeight = getSupportedEditorHeight(value)
    applyEditorHeightPreference()
  }

  function saveEditorHeightPreferenceFromControl() {
    if (editorHeightPreferenceSaveTimer) {
      window.clearTimeout(editorHeightPreferenceSaveTimer)
      editorHeightPreferenceSaveTimer = null
    }

    return saveEditorPreference(preferredBodyFormatCode, preferredMarkdownEditType, preferredEditorHeight)
      .then(function () {
        syncEditorHeightControls()
        setStatus('Editor height preference saved', 'saved')
      })
  }

  function queueEditorHeightPreferenceSave() {
    if (editorHeightPreferenceSaveTimer) {
      window.clearTimeout(editorHeightPreferenceSaveTimer)
    }

    editorHeightPreferenceSaveTimer = window.setTimeout(function () {
      editorHeightPreferenceSaveTimer = null
      saveEditorHeightPreferenceFromControl().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not save editor height'), 'error')
      })
    }, 400)
  }

  function beginEditorHeightResize(event) {
    if (event.button !== 0 || $('#editor-height-resizer').attr('aria-disabled') === 'true') {
      return
    }

    if (editorHeightPreferenceSaveTimer) {
      window.clearTimeout(editorHeightPreferenceSaveTimer)
      editorHeightPreferenceSaveTimer = null
    }

    editorHeightDragState = {
      pointerId: event.pointerId,
      startY: event.clientY,
      startHeight: preferredEditorHeight
    }

    event.currentTarget.setPointerCapture(event.pointerId)
    $(event.currentTarget).addClass('is-dragging')
    $('body').addClass('is-resizing-editor')
    event.preventDefault()
  }

  function updateEditorHeightResize(event) {
    if (!editorHeightDragState || editorHeightDragState.pointerId !== event.pointerId) {
      return
    }

    const delta = Math.round(event.clientY - editorHeightDragState.startY)
    previewEditorHeightPreference(editorHeightDragState.startHeight + delta)
    event.preventDefault()
  }

  function finishEditorHeightResize(event) {
    if (!editorHeightDragState || editorHeightDragState.pointerId !== event.pointerId) {
      return
    }

    const startHeight = editorHeightDragState.startHeight
    editorHeightDragState = null
    $(event.currentTarget).removeClass('is-dragging')
    $('body').removeClass('is-resizing-editor')

    if (event.currentTarget.hasPointerCapture(event.pointerId)) {
      event.currentTarget.releasePointerCapture(event.pointerId)
    }

    if (preferredEditorHeight !== startHeight) {
      saveEditorHeightPreferenceFromControl().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not save editor height'), 'error')
      })
    }
  }

  function cancelEditorHeightResize() {
    if (!editorHeightDragState) {
      return
    }

    const dragState = editorHeightDragState
    const resizer = document.getElementById('editor-height-resizer')
    editorHeightDragState = null
    $('#editor-height-resizer').removeClass('is-dragging')
    $('body').removeClass('is-resizing-editor')

    if (resizer && resizer.hasPointerCapture(dragState.pointerId)) {
      resizer.releasePointerCapture(dragState.pointerId)
    }

    previewEditorHeightPreference(dragState.startHeight)
  }

  function resizeEditorFromKeyboard(event) {
    let nextHeight = null

    switch (event.key) {
      case 'ArrowUp':
      case 'ArrowLeft':
        nextHeight = preferredEditorHeight - editorHeightStep
        break
      case 'ArrowDown':
      case 'ArrowRight':
        nextHeight = preferredEditorHeight + editorHeightStep
        break
      case 'PageUp':
        nextHeight = preferredEditorHeight - (editorHeightStep * 4)
        break
      case 'PageDown':
        nextHeight = preferredEditorHeight + (editorHeightStep * 4)
        break
      case 'Home':
        nextHeight = minimumEditorHeight
        break
      case 'End':
        nextHeight = maximumEditorHeight
        break
      default:
        return
    }

    event.preventDefault()
    previewEditorHeightPreference(nextHeight)
    queueEditorHeightPreferenceSave()
  }

  function renderEmptyEditor() {
    taskSelectionGeneration += 1
    currentTask = null
    revealedTaskDetails = false
    $('#task-form').prop('hidden', true)
    $('#task-empty-details').prop('hidden', false)
    $('#task-empty-details strong').text(currentView === 'trash' ? 'No task selected in Trash' : 'No task selected')
    $('#task-empty-details span').text(currentView === 'trash'
      ? 'Select a task in Trash to review it, restore it, or delete it permanently.'
      : 'Select a task to see its details.')
    isDirty = false
    isEditorReady = false
    setEditorHeightControlEnabled(false)
    cleanFieldSnapshot = null
    cleanTaskSnapshot = null
    clearValidationState()

    const emptyEditorHtml = '<div class="empty-editor">Select a task to edit the body.</div>'
    if (window.Editor && typeof window.Editor.destroy === 'function') {
      // The editor shows the placeholder once any editor that is still initializing has
      // finished; replacing the host earlier would break that editor's initialization.
      window.Editor.destroy(emptyEditorHtml)
    } else {
      $('#editor-host').html(emptyEditorHtml)
    }

    $('#task-status-label')
      .text('No task selected')
      .attr('title', 'No task selected')
      .removeClass('is-waiting-context')
    $('#task-id-label').text('').prop('hidden', true)
    $('#task-read-only-notice').prop('hidden', true)
    $('#task-form').removeClass('is-task-read-only').attr('aria-readonly', null)
    $('#task-editable-details, #task-editable-body').prop('hidden', false)
    $('#task-read-only-details, #task-read-only-body').prop('hidden', true)
    $('#task-read-only-details, #task-read-only-body-content').empty()
    $('#task-title').val('')
    $('#task-list-owner').val('')
    $('#task-type').val('')
    $('#task-priority').val('')
    $('#task-deadline').val('')
    $('#task-source').val('')
    $('#task-source-reference').val('')
    $('#task-source-url').val('')
    $('#task-owner').val('')
    $('#task-responsible').val('')
    setTaskTags([])
    $('#editor-mode').val(getSupportedBodyFormatCode(preferredBodyFormatCode))
    $('#waiting-text').val('')
    $('#task-form input, #task-form select').prop('disabled', true)
    syncWaitingClearButton()
    $('#complete-button, #cancel-button, #save-button, #task-detail-context-menu-button').prop('disabled', true)
    $('#cancel-button').prop('hidden', false)
    $('#task-detail-context-menu-button').prop('hidden', true)
    closeTaskActionMenu()
    $('#editor-mode').prop('disabled', !lookups)
    $('#comment-text').val('').removeClass('is-invalid')
    setCommentControlsEnabled(false)
    renderRelationships([])
    $('#relationship-type, #relationship-task, #relationship-add-button').prop('disabled', true)
    renderChecklist([])
    renderAttachments([])
    renderTimeline([])
    setStatus('Ready', 'ready')
    renderTaskList()
  }

  function waitForNextPaint() {
    return new Promise(function (resolve) {
      window.requestAnimationFrame(function () {
        window.requestAnimationFrame(resolve)
      })
    })
  }

  function getLayoutPreferenceValue(key, fallback) {
    const value = Number(layoutPreference[key])
    return Number.isFinite(value) && value > 0 ? value : fallback
  }

  function normalizeLayoutMode(layoutMode) {
    const normalizedLayoutMode = String(layoutMode || '').trim().toUpperCase()

    if (normalizedLayoutMode === layoutModeCodes.sideBySide || normalizedLayoutMode === layoutModeCodes.stacked) {
      return normalizedLayoutMode
    }

    return layoutModeCodes.auto
  }

  function normalizeColorScheme(colorScheme) {
    return String(colorScheme || '').trim().toUpperCase() === colorSchemeCodes.dark
      ? colorSchemeCodes.dark
      : colorSchemeCodes.light
  }

  function normalizeFontSize(fontSize) {
    const normalizedFontSize = String(fontSize || '').trim().toUpperCase()
    if (Object.values(fontSizeCodes).includes(normalizedFontSize)) {
      return normalizedFontSize
    }

    return fontSizeCodes.standard
  }

  function getFontSizePixels(fontSize) {
    return fontSizePixelsByCode[normalizeFontSize(fontSize)]
  }

  function normalizeTaskFilterLayout(taskFilterLayout) {
    return String(taskFilterLayout || '').trim().toUpperCase() === taskFilterLayoutCodes.expanded
      ? taskFilterLayoutCodes.expanded
      : taskFilterLayoutCodes.compact
  }

  function normalizeUnsavedChangesAction(unsavedChangesAction) {
    return String(unsavedChangesAction || '').trim().toUpperCase() === unsavedChangesActionCodes.save
      ? unsavedChangesActionCodes.save
      : unsavedChangesActionCodes.ask
  }

  function normalizeFinishedTaskNavigation(mode) {
    return String(mode || '').trim().toUpperCase() === finishedTaskNavigationCodes.switchToView
      ? finishedTaskNavigationCodes.switchToView
      : finishedTaskNavigationCodes.stayWithUndo
  }

  function shouldStayInViewOnFinish(type) {
    return (type === 'task.complete' || type === 'task.cancel')
      && normalizeFinishedTaskNavigation(layoutPreference.finishedTaskNavigation) === finishedTaskNavigationCodes.stayWithUndo
  }

  function applyColorScheme(colorScheme) {
    const normalizedColorScheme = normalizeColorScheme(colorScheme)
    const isDark = normalizedColorScheme === colorSchemeCodes.dark
    const darkThemeStylesheet = document.getElementById('dark-theme-stylesheet')

    layoutPreference.colorScheme = normalizedColorScheme
    document.documentElement.classList.toggle('theme-dark', isDark)
    document.documentElement.style.colorScheme = isDark ? 'dark' : 'light'
    $('#color-scheme').val(normalizedColorScheme)

    if (darkThemeStylesheet) {
      darkThemeStylesheet.disabled = !isDark
    }

    try {
      window.localStorage.setItem(colorSchemeStorageKey, normalizedColorScheme)
    } catch {
      // The persisted bridge preference remains authoritative.
    }

    if (window.Editor && typeof window.Editor.setColorScheme === 'function') {
      window.Editor.setColorScheme(normalizedColorScheme)
    }

    syncPreferenceControls()
  }

  function saveLayoutPreference() {
    if (layoutPreferenceSaveTimer) {
      window.clearTimeout(layoutPreferenceSaveTimer)
      layoutPreferenceSaveTimer = null
    }

    return sendBridgeMessage('layout.preference.save', {
      taskListWidth: layoutPreference.taskListWidth,
      taskListHeight: layoutPreference.taskListHeight,
      layoutMode: layoutPreference.layoutMode,
      taskFilterLayout: layoutPreference.taskFilterLayout,
      unsavedChangesAction: layoutPreference.unsavedChangesAction,
      finishedTaskNavigation: normalizeFinishedTaskNavigation(layoutPreference.finishedTaskNavigation),
      upcomingDeadlineDays: normalizeUpcomingDeadlineDays(layoutPreference.upcomingDeadlineDays),
      showSourceFields: layoutPreference.showSourceFields,
      showOwner: layoutPreference.showOwner,
      showResponsible: layoutPreference.showResponsible,
      showRelationships: layoutPreference.showRelationships,
      allowEditingCompletedTasks: layoutPreference.allowEditingCompletedTasks,
      allowEditingCancelledTasks: layoutPreference.allowEditingCancelledTasks,
      taskSelectionCoachmarkSeen: layoutPreference.taskSelectionCoachmarkSeen,
      fontSize: layoutPreference.fontSize,
      colorScheme: layoutPreference.colorScheme,
      taskSortModes: taskSortModes,
      taskSortDirections: taskSortDirections,
      taskListScope: layoutPreference.taskListScope
    }).then(function () {
      return true
    }).catch(function (error) {
      setStatus(getErrorMessage(error, 'Could not save layout preference'), 'error')
      return false
    })
  }

  function scheduleLayoutPreferenceSave() {
    if (layoutPreferenceSaveTimer) {
      window.clearTimeout(layoutPreferenceSaveTimer)
    }

    layoutPreferenceSaveTimer = window.setTimeout(saveLayoutPreference, 250)
  }

  async function loadLayoutPreference() {
    const preference = await sendBridgeMessage('layout.preference.get', {})
    layoutPreference.taskListWidth = preference.taskListWidth || defaultTaskListWidth
    layoutPreference.taskListHeight = preference.taskListHeight || Math.round(window.innerHeight * 0.34)
    layoutPreference.layoutMode = normalizeLayoutMode(preference.layoutMode)
    layoutPreference.taskFilterLayout = normalizeTaskFilterLayout(preference.taskFilterLayout)
    layoutPreference.showSourceFields = preference.showSourceFields === true
    layoutPreference.showOwner = preference.showOwner === true
    layoutPreference.showResponsible = preference.showResponsible === true
    layoutPreference.showRelationships = preference.showRelationships === true
    layoutPreference.allowEditingCompletedTasks = preference.allowEditingCompletedTasks === true
    layoutPreference.allowEditingCancelledTasks = preference.allowEditingCancelledTasks === true
    layoutPreference.taskSelectionCoachmarkSeen = preference.taskSelectionCoachmarkSeen === true
    layoutPreference.taskListScope = preference.taskListScope || null
    hasLoadedLayoutPreference = true
    taskSortModes = normalizeTaskSortModes(preference.taskSortModes)
    layoutPreference.taskSortModes = taskSortModes
    taskSortDirections = normalizeTaskSortDirections(preference.taskSortDirections, preference.taskSortModes)
    layoutPreference.taskSortDirections = taskSortDirections
    applyFontSize(preference.fontSize)
    applyColorScheme(preference.colorScheme)
    applyUnsavedChangesAction(preference.unsavedChangesAction)
    applyFinishedTaskNavigation(preference.finishedTaskNavigation)
    applyTaskFilterLayout()
    layoutPreference.upcomingDeadlineDays = normalizeUpcomingDeadlineDays(preference.upcomingDeadlineDays)
    $('#upcoming-deadline-days').val(String(layoutPreference.upcomingDeadlineDays))
    applyStoredLayoutSplit(false)
    syncTaskSortControl()
    if (tasks.length > 0) {
      renderTaskList()
    }
  }

  function clampSplitValue(value, minimum, maximum) {
    return Math.max(minimum, Math.min(maximum, value))
  }

  function getLayoutBounds() {
    const workspace = $('.workspace-shell')[0]
    const rect = workspace.getBoundingClientRect()
    const topbar = $('.app-topbar')[0]
    const topbarHeight = topbar ? topbar.getBoundingClientRect().height : 64

    return {
      width: rect.width > 320 ? rect.width : window.innerWidth,
      height: rect.height > 240
        ? rect.height
        : Math.max(320, window.innerHeight - topbarHeight)
    }
  }

  function setTaskListWidth(width, shouldSave) {
    const bounds = getLayoutBounds()
    const rail = $('.task-view-rail')[0]
    const railWidth = rail && getComputedStyle(rail).display !== 'none'
      ? rail.getBoundingClientRect().width
      : 0
    const maximumWidth = Math.max(300, bounds.width - railWidth - 520)
    const clampedWidth = clampSplitValue(width, 300, maximumWidth)
    document.documentElement.style.setProperty('--task-list-width', `${clampedWidth}px`)
    layoutPreference.taskListWidth = Math.round(clampedWidth)

    if (shouldSave) {
      scheduleLayoutPreferenceSave()
    }

    positionTaskFilterPopover()
  }

  function setTaskListHeight(height, shouldSave) {
    const bounds = getLayoutBounds()
    const maximumHeight = Math.max(
      230,
      Math.min(Math.round(bounds.height * 0.44), bounds.height - 420))
    const clampedHeight = clampSplitValue(height, 220, maximumHeight)
    document.documentElement.style.setProperty('--task-list-height', `${clampedHeight}px`)
    layoutPreference.taskListHeight = Math.round(clampedHeight)

    if (shouldSave) {
      scheduleLayoutPreferenceSave()
    }
  }

  function isWideLayout() {
    if (layoutPreference.layoutMode === layoutModeCodes.sideBySide) {
      return true
    }

    if (layoutPreference.layoutMode === layoutModeCodes.stacked) {
      return false
    }

    return wideLayoutMediaQuery.matches
  }

  function applyLayoutMode() {
    $('html')
      .toggleClass('layout-mode-side-by-side', layoutPreference.layoutMode === layoutModeCodes.sideBySide)
      .toggleClass('layout-mode-stacked', layoutPreference.layoutMode === layoutModeCodes.stacked)
    $('#layout-mode').val(layoutPreference.layoutMode)
    syncPreferenceControls()
  }

  function applyFontSize(fontSize) {
    const normalizedFontSize = normalizeFontSize(fontSize)
    const fontSizePixels = getFontSizePixels(normalizedFontSize)

    layoutPreference.fontSize = normalizedFontSize
    document.documentElement.style.setProperty('--app-font-size', `${fontSizePixels}px`)
    if (window.Editor && typeof window.Editor.setBaseFontSize === 'function') {
      window.Editor.setBaseFontSize(fontSizePixels)
    }
    $('#font-size').val(normalizedFontSize)
    syncPreferenceControls()
    positionTaskFilterPopover()
  }

  function isCompactTaskFilterLayout() {
    return layoutPreference.taskFilterLayout === taskFilterLayoutCodes.compact
  }

  function applyTaskFilterLayout() {
    layoutPreference.taskFilterLayout = normalizeTaskFilterLayout(layoutPreference.taskFilterLayout)
    const isExpanded = layoutPreference.taskFilterLayout === taskFilterLayoutCodes.expanded
    const $popover = $('#task-filter-popover')
    const $filterMenu = $('.task-filter-menu')
    const $tagFilter = $('#task-tag-filter')

    if ($tagFilter.hasClass('select2-hidden-accessible')) {
      $tagFilter.select2('close')
    }

    $('html').toggleClass('task-filter-layout-expanded', isExpanded)
    $('#task-filter-layout').val(layoutPreference.taskFilterLayout)
    $('#task-filter-button').attr('aria-expanded', 'false')

    if ($popover.length && $filterMenu.length) {
      $popover
        .appendTo($filterMenu)
        .prop('hidden', !isExpanded)
        .removeAttr('style')
    }

    syncPreferenceControls()
  }

  function applyTaskSectionVisibility() {
    const hiddenDetails = []
    if (currentTask) {
      if (!layoutPreference.showSourceFields && (currentTask.taskSourceCode || currentTask.sourceReference || currentTask.sourceUrl)) hiddenDetails.push('Source')
      if (!layoutPreference.showOwner && currentTask.owner) hiddenDetails.push('Owner')
      if (!layoutPreference.showResponsible && currentTask.responsible) hiddenDetails.push('Responsible')
      if (!layoutPreference.showRelationships && currentRelationshipCount > 0) hiddenDetails.push(`Relationships (${currentRelationshipCount})`)
    }
    $('#task-hidden-context').prop('hidden', hiddenDetails.length === 0)
    $('#task-hidden-context-summary').text(`Additional details: ${hiddenDetails.join(', ')}`)
    $('#task-hidden-context-toggle').attr('aria-expanded', String(revealedTaskDetails))
      .text(revealedTaskDetails ? 'Hide additional details' : 'Show additional details')
    const showOwner = layoutPreference.showOwner || (revealedTaskDetails && !!currentTask?.owner)
    const showResponsible = layoutPreference.showResponsible || (revealedTaskDetails && !!currentTask?.responsible)
    const showOwnershipFields = showOwner || showResponsible
    $('.source-grid').prop('hidden', !(layoutPreference.showSourceFields || (revealedTaskDetails && hiddenDetails.includes('Source'))))
    $('.ownership-grid')
      .prop('hidden', !showOwnershipFields)
      .toggleClass(
        'is-single-field',
        showOwnershipFields && !(showOwner && showResponsible))
    $('.owner-field').prop('hidden', !showOwner)
    $('.responsible-field').prop('hidden', !showResponsible)
    $('.relationships-section').prop('hidden', !(layoutPreference.showRelationships || (revealedTaskDetails && currentRelationshipCount > 0)))
    $('#show-source-fields').prop('checked', layoutPreference.showSourceFields)
    $('#show-owner').prop('checked', layoutPreference.showOwner)
    $('#show-responsible').prop('checked', layoutPreference.showResponsible)
    $('#show-relationships').prop('checked', layoutPreference.showRelationships)
    $('#allow-editing-completed-tasks').prop('checked', layoutPreference.allowEditingCompletedTasks)
    $('#allow-editing-cancelled-tasks').prop('checked', layoutPreference.allowEditingCancelledTasks)
    if (currentTask && !isTaskEditable(currentTask)) {
      renderReadOnlyTaskDetails(currentTask)
    }
  }

  function applyStoredLayoutSplit(shouldSave) {
    applyLayoutMode()
    applyTaskSectionVisibility()
    setTaskListWidth(getLayoutPreferenceValue('taskListWidth', defaultTaskListWidth), shouldSave)
    setTaskListHeight(getLayoutPreferenceValue('taskListHeight', Math.round(window.innerHeight * 0.34)), shouldSave)
    $('#layout-resizer').attr('aria-orientation', isWideLayout() ? 'vertical' : 'horizontal')
  }

  function switchLayoutMode() {
    layoutPreference.layoutMode = normalizeLayoutMode($('#layout-mode').val())
    applyStoredLayoutSplit(false)
    saveLayoutPreference().then(function (wasSaved) {
      if (wasSaved) {
        setStatus('Layout preference saved', 'saved')
      }
    })
  }

  function saveTaskDetailPreference(event) {
    const preferenceName = taskDetailPreferenceByControlId[event.currentTarget.id]
    if (!preferenceName) {
      return
    }

    layoutPreference[preferenceName] = $(event.currentTarget).prop('checked')
    applyTaskSectionVisibility()
    applyCurrentTaskEditability()
    saveLayoutPreference().then(function (wasSaved) {
      if (wasSaved) {
        const statusMessage = preferenceName.startsWith('show')
          ? 'Display preference saved'
          : 'Editing preference saved'
        setStatus(statusMessage, 'saved')
      }
    })
  }

  function switchTaskFilterLayout() {
    layoutPreference.taskFilterLayout = normalizeTaskFilterLayout($('#task-filter-layout').val())
    applyTaskFilterLayout()
    saveLayoutPreference().then(function (wasSaved) {
      if (wasSaved) {
        setStatus('Task filter layout saved', 'saved')
      }
    })
  }

  function applyUnsavedChangesAction(unsavedChangesAction) {
    const normalizedAction = normalizeUnsavedChangesAction(unsavedChangesAction)
    layoutPreference.unsavedChangesAction = normalizedAction
    $('#unsaved-changes-action').val(normalizedAction)
    syncPreferenceControls()
  }

  function switchUnsavedChangesAction() {
    applyUnsavedChangesAction($('#unsaved-changes-action').val())
    saveLayoutPreference().then(function (wasSaved) {
      if (wasSaved) {
        setStatus('Unsaved changes preference saved', 'saved')
      }
    })
  }

  function applyFinishedTaskNavigation(mode) {
    const normalizedMode = normalizeFinishedTaskNavigation(mode)
    layoutPreference.finishedTaskNavigation = normalizedMode
    $('#finished-task-navigation').val(normalizedMode)
    syncPreferenceControls()
  }

  function switchFinishedTaskNavigation() {
    applyFinishedTaskNavigation($('#finished-task-navigation').val())
    saveLayoutPreference().then(function (wasSaved) {
      if (wasSaved) {
        setStatus('Finishing preference saved', 'saved')
      }
    })
  }

  function previewUpcomingDeadlineDays() {
    const raw = String($('#upcoming-deadline-days').val() || '').trim()
    if (!/^\d+$/.test(raw)) {
      return
    }

    const parsed = Number(raw)
    if (parsed < minimumUpcomingDeadlineDays || parsed > maximumUpcomingDeadlineDays) {
      return
    }

    layoutPreference.upcomingDeadlineDays = parsed
    renderTaskList()
  }

  function switchUpcomingDeadlineDays() {
    const normalized = normalizeUpcomingDeadlineDays($('#upcoming-deadline-days').val())
    layoutPreference.upcomingDeadlineDays = normalized
    $('#upcoming-deadline-days').val(String(normalized))
    renderTaskList()
    saveLayoutPreference().then(function (wasSaved) {
      if (wasSaved) {
        setStatus('Upcoming deadline preference saved', 'saved')
      }
    })
  }

  function switchColorScheme() {
    applyColorScheme($('#color-scheme').val())
    saveLayoutPreference().then(function (wasSaved) {
      if (wasSaved) {
        setStatus('Color scheme saved', 'saved')
      }
    })
  }

  function bindLayoutResizer() {
    const $resizer = $('#layout-resizer')

    applyStoredLayoutSplit(false)

    const onMediaChange = function () {
      applyStoredLayoutSplit(false)
    }

    if (typeof wideLayoutMediaQuery.addEventListener === 'function') {
      wideLayoutMediaQuery.addEventListener('change', onMediaChange)
    } else if (typeof wideLayoutMediaQuery.addListener === 'function') {
      wideLayoutMediaQuery.addListener(onMediaChange)
    }

    $resizer.on('pointerdown', function (event) {
      event.preventDefault()
      const sidebar = $('.task-sidebar')[0]
      const sidebarRect = sidebar.getBoundingClientRect()
      $resizer.addClass('is-dragging')

      $(document).on('pointermove.layoutResizer', function (moveEvent) {
        if (isWideLayout()) {
          setTaskListWidth(moveEvent.clientX - sidebarRect.left, true)
        } else {
          setTaskListHeight(moveEvent.clientY - sidebarRect.top, true)
        }
      })

      $(document).on('pointerup.layoutResizer pointercancel.layoutResizer', function () {
        $resizer.removeClass('is-dragging')
        $(document).off('.layoutResizer')
        saveLayoutPreference()
      })
    })

    $resizer.on('keydown', function (event) {
      const step = event.shiftKey ? 40 : 20
      const currentWidth = getLayoutPreferenceValue('taskListWidth', defaultTaskListWidth)
      const currentHeight = getLayoutPreferenceValue('taskListHeight', Math.round(window.innerHeight * 0.34))

      if (isWideLayout() && (event.key === 'ArrowLeft' || event.key === 'ArrowRight')) {
        event.preventDefault()
        setTaskListWidth(currentWidth + (event.key === 'ArrowRight' ? step : -step), true)
      }

      if (!isWideLayout() && (event.key === 'ArrowUp' || event.key === 'ArrowDown')) {
        event.preventDefault()
        setTaskListHeight(currentHeight + (event.key === 'ArrowDown' ? step : -step), true)
      }
    })
  }

  function scheduleEditorPreload() {
    if (!window.Editor || typeof window.Editor.preloadHtml !== 'function') {
      return
    }

    const preload = function () {
      window.Editor.preloadHtml().catch(function () {
        // The visible editor initialization path reports load errors when needed.
      })
    }

    if (typeof window.requestIdleCallback === 'function') {
      window.requestIdleCallback(preload, { timeout: 3000 })
      return
    }

    window.setTimeout(preload, 1500)
  }

  function getTaskSearchQuery() {
    return $('#task-search').val().toString().trim().toLowerCase()
  }

  function taskNumberFromQuery(query) {
    return /^#\d+$/.test(query) ? Number(query.slice(1)) : null
  }

  function getSelectedTaskTagFilters() {
    return getSelectedTaskTagFilterValues().map(function (tag) {
      return String(tag).toLocaleLowerCase()
    })
  }

  function switchFontSize() {
    applyFontSize($('#font-size').val())
    saveLayoutPreference().then(function (wasSaved) {
      if (wasSaved) {
        setStatus('Font size saved', 'saved')
      }
    })
  }

  function getSelectedTaskTagFilterValues() {
    return ($('#task-tag-filter').val() || []).map(function (tag) {
      return String(tag)
    })
  }

  function getTaskListFilterValue(selector) {
    return ($(selector).val() || '').toString().trim().toUpperCase()
  }

  function getTaskListFilterName(items, code) {
    const match = (items || []).find(function (item) {
      return item.code === code
    })
    return match ? match.name : code
  }

  function setTaskFilterPopoverOpen(isOpen, shouldFocus) {
    const $popover = $('#task-filter-popover')
    const $button = $('#task-filter-button')

    if (!isCompactTaskFilterLayout()) {
      $popover
        .appendTo($('.task-filter-menu'))
        .prop('hidden', false)
        .removeAttr('style')
      $button.attr('aria-expanded', 'false')
      return
    }

    if (isOpen && !$popover.parent().is('body')) {
      $popover.appendTo(document.body)
    }

    $popover.prop('hidden', !isOpen)
    $button.attr('aria-expanded', isOpen ? 'true' : 'false')

    if (!isOpen) {
      const $filter = $('#task-tag-filter')
      if ($filter.hasClass('select2-hidden-accessible')) {
        $filter.select2('close')
      }
      return
    }

    positionTaskFilterPopover()

    if (shouldFocus) {
      $('#task-type-filter').trigger('focus')
    }
  }

  function positionTaskFilterPopover() {
    const popover = document.querySelector('#task-filter-popover')
    const button = document.querySelector('#task-filter-button')
    const sidebar = document.querySelector('.task-sidebar')
    if (!isCompactTaskFilterLayout() || !popover || !button || !sidebar || popover.hidden) {
      return
    }

    const viewportInset = 12
    const sidebarInset = 12
    const buttonRect = button.getBoundingClientRect()
    const sidebarRect = sidebar.getBoundingClientRect()
    const availableWidth = Math.max(
      0,
      Math.min(sidebarRect.right, window.innerWidth - viewportInset)
        - Math.max(sidebarRect.left, viewportInset)
        - (sidebarInset * 2))
    const width = Math.min(340, availableWidth)
    const minimumLeft = Math.max(sidebarRect.left + sidebarInset, viewportInset)
    const maximumLeft = Math.min(
      sidebarRect.right - sidebarInset - width,
      window.innerWidth - viewportInset - width)
    const left = Math.max(
      minimumLeft,
      Math.min(buttonRect.right - width, maximumLeft))
    const top = buttonRect.bottom + 8
    const maximumHeight = Math.max(180, window.innerHeight - top - viewportInset)

    Object.assign(popover.style, {
      top: `${Math.round(top)}px`,
      right: 'auto',
      left: `${Math.round(left)}px`,
      width: `${Math.round(width)}px`,
      maxHeight: `${Math.round(maximumHeight)}px`
    })
  }

  function renderTaskFilterSummary() {
    const selectedTags = getSelectedTaskTagFilterValues()
    const taskTypeCode = getTaskListFilterValue('#task-type-filter')
    const taskStatusCode = getTaskListFilterValue('#task-status-filter')
    const taskPriorityCode = getTaskListFilterValue('#task-priority-filter')
    const query = getTaskSearchQuery()
    const hasFilters = query.length > 0
      || selectedTags.length > 0
      || taskTypeCode.length > 0
      || taskStatusCode.length > 0
      || taskPriorityCode.length > 0
    const activeFilterCount = selectedTags.length
      + (taskTypeCode ? 1 : 0)
      + (taskStatusCode ? 1 : 0)
      + (taskPriorityCode ? 1 : 0)

    const chips = selectedTags.map(function (tag) {
      return `<button class="task-filter-chip" type="button" data-tag="${encodeAttribute(tag)}" aria-label="Remove tag filter: ${encodeAttribute(tag)}" title="Remove tag filter">Tag: ${encodeText(tag)}</button>`
    })
    if (taskTypeCode) {
      const taskTypeName = getTaskListFilterName(lookups.taskTypes, taskTypeCode)
      chips.push(`<button class="task-filter-chip" type="button" data-filter="task-type" aria-label="Remove task type filter: ${encodeAttribute(taskTypeName)}" title="Remove task type filter">Type: ${encodeText(taskTypeName)}</button>`)
    }
    if (taskStatusCode) {
      const taskStatusName = getTaskListFilterName(lookups.taskStatuses, taskStatusCode)
      chips.push(`<button class="task-filter-chip" type="button" data-filter="task-status" aria-label="Remove status filter: ${encodeAttribute(taskStatusName)}" title="Remove status filter">Status: ${encodeText(taskStatusName)}</button>`)
    }
    if (taskPriorityCode) {
      const taskPriorityName = getTaskListFilterName(lookups.taskPriorities, taskPriorityCode)
      chips.push(`<button class="task-filter-chip" type="button" data-filter="task-priority" aria-label="Remove priority filter: ${encodeAttribute(taskPriorityName)}" title="Remove priority filter">Priority: ${encodeText(taskPriorityName)}</button>`)
    }

    $('#task-filter-chips').html(chips.join(''))
    $('#task-filter-summary').prop('hidden', activeFilterCount === 0)
    $('#task-filter-clear').prop('hidden', !hasFilters || activeFilterCount === 0)
    $('#task-filter-count-badge')
      .text(activeFilterCount)
    $('#task-filter-button')
      .toggleClass('has-active-filters', activeFilterCount > 0)
      .attr(
        'aria-label',
        activeFilterCount === 0
          ? 'Filter tasks'
          : `Filter tasks, ${activeFilterCount} selected`)
  }

  function clearTaskFilters() {
    $('#task-search').val('')
    $('#task-tag-filter').val([]).trigger('change.select2')
    $('#task-type-filter, #task-status-filter, #task-priority-filter').val('')
    setTaskFilterPopoverOpen(false, false)
    renderTaskList()
  }

  function compareTaskText(left, right) {
    return String(left || '').localeCompare(String(right || ''), undefined, {
      sensitivity: 'base',
      numeric: true
    })
  }

  function parseTaskDate(value) {
    if (!value) {
      return null
    }

    const parsed = Date.parse(value)
    return Number.isFinite(parsed) ? parsed : null
  }

  function compareNullableValues(left, right, direction) {
    if (left === null && right === null) return 0
    if (left === null) return 1
    if (right === null) return -1
    return (left - right) * direction
  }

  function compareTaskTieBreakers(left, right) {
    return compareTaskText(left.title, right.title) || left.id - right.id
  }

  function sortTasksForCurrentView(filteredTasks) {
    const mode = getCurrentTaskSortMode()
    const direction = getCurrentTaskSortDirection() === taskSortDirectionCodes.descending ? -1 : 1
    if (mode === defaultTaskSortMode) {
      const orderedTasks = filteredTasks.slice()
      return direction === -1 ? orderedTasks.reverse() : orderedTasks
    }

    return filteredTasks.slice().sort(function (left, right) {
      let comparison = 0

      switch (mode) {
        case 'PRIORITY':
          comparison = compareNullableValues(
            Number.isFinite(left.taskPrioritySortOrder) ? left.taskPrioritySortOrder : null,
            Number.isFinite(right.taskPrioritySortOrder) ? right.taskPrioritySortOrder : null,
            direction)
          comparison = comparison || compareNullableValues(
            parseTaskDate(left.deadline),
            parseTaskDate(right.deadline),
            direction)
          break
        case 'DUE_DATE':
          comparison = compareNullableValues(
            parseTaskDate(left.deadline),
            parseTaskDate(right.deadline),
            direction)
          comparison = comparison || compareNullableValues(
            Number.isFinite(left.taskPrioritySortOrder) ? left.taskPrioritySortOrder : null,
            Number.isFinite(right.taskPrioritySortOrder) ? right.taskPrioritySortOrder : null,
            direction)
          break
        case 'WAITING_LONGEST':
          comparison = compareNullableValues(
            parseTaskDate(left.waitingSince),
            parseTaskDate(right.waitingSince),
            direction)
          break
        case 'RECENTLY_UPDATED':
          comparison = compareNullableValues(
            parseTaskDate(left.updatedAt),
            parseTaskDate(right.updatedAt),
            direction)
          break
        case 'NEWEST_CREATED':
          comparison = compareNullableValues(
            parseTaskDate(left.createdAt),
            parseTaskDate(right.createdAt),
            direction)
          break
        case 'TITLE_ASC':
          comparison = compareTaskText(left.title, right.title) * direction
          break
        case 'TASK_TYPE':
          comparison = compareNullableValues(
            Number.isFinite(left.taskTypeSortOrder) ? left.taskTypeSortOrder : null,
            Number.isFinite(right.taskTypeSortOrder) ? right.taskTypeSortOrder : null,
            direction)
          comparison = comparison || compareTaskText(left.taskTypeName, right.taskTypeName) * direction
          break
        case 'STATUS':
          comparison = compareNullableValues(
            Number.isFinite(left.taskStatusSortOrder) ? left.taskStatusSortOrder : null,
            Number.isFinite(right.taskStatusSortOrder) ? right.taskStatusSortOrder : null,
            direction)
          comparison = comparison || compareTaskText(left.taskStatusName, right.taskStatusName) * direction
          break
      }

      return comparison || compareTaskTieBreakers(left, right)
    })
  }

  function getVisibleTasks() {
    const query = getTaskSearchQuery()
    const taskNumber = taskNumberFromQuery(query)
    const selectedTags = getSelectedTaskTagFilters()
    const taskTypeCode = getTaskListFilterValue('#task-type-filter')
    const taskStatusCode = getTaskListFilterValue('#task-status-filter')
    const taskPriorityCode = getTaskListFilterValue('#task-priority-filter')

    const filteredTasks = tasks.filter(function (task) {
      const taskTags = (task.tags || []).map(function (tag) {
        return String(tag).toLocaleLowerCase()
      })
      const matchesSearch = taskNumber !== null
        ? task.id === taskNumber
        : !query || task.title.toLowerCase().includes(query)
          || task.taskTypeName.toLowerCase().includes(query)
          || task.taskStatusName.toLowerCase().includes(query)
          || (task.taskPriorityName || '').toLowerCase().includes(query)
          || (task.activeWaitingForLabel || '').toLowerCase().includes(query)
          || (task.owner || '').toLowerCase().includes(query)
          || (task.responsible || '').toLowerCase().includes(query)
          || (isGlobalTaskListScope() && (task.taskListName || '').toLowerCase().includes(query))
          || taskTags.some(function (tag) { return tag.includes(query) })
      const matchesTags = selectedTags.length === 0
        || selectedTags.some(function (selectedTag) {
          return taskTags.includes(selectedTag)
        })
      const matchesTaskType = !taskTypeCode || task.taskTypeCode === taskTypeCode
      const matchesStatus = !taskStatusCode || task.taskStatusCode === taskStatusCode
      const matchesPriority = !taskPriorityCode || task.taskPriorityCode === taskPriorityCode

      return matchesSearch && matchesTags && matchesTaskType && matchesStatus && matchesPriority
    })

    return sortTasksForCurrentView(filteredTasks)
  }

  function isFinishedTask(task) {
    return task.taskStatusCode === 'COMPLETED' || task.taskStatusCode === 'CANCELLED'
  }

  function isTaskUrgent(task) {
    return task && task.taskStatusCode === 'ACTIVE' && task.taskPriorityCode === 'URGENT'
  }

  function renderAttentionTaskGroup(label, groupedTasks) {
    if (groupedTasks.length === 0) {
      return ''
    }

    return `
      <section class="task-list-attention-group" aria-label="${encodeAttribute(label)}">
        <h3 class="task-list-group-heading">
          <span>${encodeText(label)}</span>
          <span class="task-list-group-count">${groupedTasks.length}</span>
        </h3>
        <div class="task-list-group">
          ${groupedTasks.map(renderTaskRowShell).join('')}
        </div>
      </section>
    `
  }

  function renderAttentionTaskGroups(visibleTasks) {
    const urgentAndOverdue = visibleTasks.filter(function (task) {
      return isTaskUrgent(task) && isTaskOverdue(task)
    })
    const overdue = visibleTasks.filter(function (task) {
      return isTaskOverdue(task) && !isTaskUrgent(task)
    })
    const urgent = visibleTasks.filter(function (task) {
      return isTaskUrgent(task) && !isTaskOverdue(task)
    })

    return [
      renderAttentionTaskGroup('Urgent and overdue', urgentAndOverdue),
      renderAttentionTaskGroup('Overdue', overdue),
      renderAttentionTaskGroup('Urgent', urgent)
    ].join('')
  }

  function getNavigableTasks() {
    const visibleTasks = getVisibleTasks()
    if (currentView === 'starred' && !starredFinishedExpanded) {
      return visibleTasks.filter(function (task) {
        return !isFinishedTask(task)
      })
    }

    return visibleTasks
  }

  function renderTaskRowShell(task) {
    const selectedClass = currentTask && currentTask.id === task.id ? ' is-selected' : ''
    const finished = isFinishedTask(task)
    const waitingClass = task.activeWaitingForLabel && !finished ? ' is-waiting' : ''
    const finishedClass = finished
      ? ` is-finished ${task.taskStatusCode === 'COMPLETED' ? 'is-completed' : 'is-cancelled'}`
      : ''
    const bulkSelectedClass = selectedTaskIds.has(task.id) ? ' is-bulk-selected' : ''
    const trashedClass = task.deletedAt ? ' is-in-trash' : ''
    const transitionReveal = getTaskTransitionReveal(task)
    const transitionClass = transitionReveal
      ? ` is-transition-reveal is-transition-${transitionReveal.kind}`
      : ''
    const transitionLabel = transitionReveal
      ? `
        <span class="task-row-transition-label">
          <span class="fluent-icon" aria-hidden="true">${transitionReveal.icon}</span>
          <span>${encodeText(transitionReveal.rowLabel)}</span>
        </span>
      `
      : ''
    const priority = task.taskPriorityName
      ? renderBadge(task.taskPriorityName, finished ? null : task.taskPriorityBackgroundColor, finished ? null : task.taskPriorityForegroundColor)
      : ''
    const deadlineBadgeClass = !task.deletedAt && isTaskOverdue(task)
      ? ' task-badge-overdue'
      : isTaskDueSoon(task)
        ? ' task-badge-due-soon'
        : ''
    const deadline = task.deadline
      ? `<span class="task-badge${deadlineBadgeClass}">Due ${encodeText(formatShortDate(task.deadline))}</span>`
      : ''
    const waiting = task.activeWaitingForLabel
      ? `<span class="task-badge${finished ? '' : ' task-badge-waiting'}">Waiting: ${encodeText(task.activeWaitingForLabel)}</span>`
      : ''
    const checklistProgress = task.checklistCount > 0
      ? `<span class="task-badge task-checklist-badge" title="Checklist: ${task.completedChecklistCount} of ${task.checklistCount} completed" aria-label="Checklist: ${task.completedChecklistCount} of ${task.checklistCount} completed"><span class="fluent-icon" aria-hidden="true">&#xE9D5;</span> ${task.completedChecklistCount}/${task.checklistCount}</span>`
      : ''
    const taskListPill = isGlobalTaskListScope()
      ? `<span class="task-badge task-list-pill">${encodeText(task.taskListName)}</span>`
      : ''
    const starGlyph = task.isStarred ? '&#xE735;' : '&#xE734;'
    const starLabel = task.isStarred ? 'Unstar task' : 'Star task'
    const starTitle = selectedClass ? `${starLabel} (F4)` : starLabel
    const passiveStarClass = task.deletedAt && task.isStarred ? ' has-passive-star' : ''
    const starControl = task.deletedAt
      ? (task.isStarred
          ? `
            <span class="task-row-star task-row-star-static is-starred" role="img" aria-label="Starred before moved to Trash" title="Starred before moved to Trash">
              <span class="fluent-icon" aria-hidden="true">${starGlyph}</span>
            </span>
          `
          : '')
      : `
        <button class="task-row-star task-row-star-button${task.isStarred ? ' is-starred' : ''}" type="button" data-task-id="${task.id}" aria-label="${starLabel}" title="${starTitle}"${selectedClass ? ' aria-keyshortcuts="F4"' : ''} aria-pressed="${String(!!task.isStarred)}">
          <span class="fluent-icon" aria-hidden="true">${starGlyph}</span>
        </button>
      `

    return `
      <div class="task-row-shell${bulkSelectedClass}${trashedClass}${passiveStarClass}" data-task-id="${task.id}">
        <label class="task-row-select-control" title="Select ${encodeAttribute(task.title)}">
          <input class="task-row-select" type="checkbox" data-task-id="${task.id}"${selectedTaskIds.has(task.id) ? ' checked' : ''} aria-label="Select ${encodeAttribute(task.title)}">
        </label>
        <button class="task-row${selectedClass}${waitingClass}${finishedClass}${transitionClass}" type="button" data-task-id="${task.id}"${selectedClass ? ' aria-current="true"' : ''}>
          ${transitionLabel}
          <span class="task-row-heading">
            <span class="task-row-title">${encodeText(task.title)}</span>
            <span class="task-id-reference task-row-id" aria-label="Task ID ${task.id}" title="Task ID ${task.id}">#${task.id}</span>
          </span>
          <span class="task-row-meta">
            ${taskListPill}
            ${renderBadge(task.taskTypeName, finished ? null : task.taskTypeBackgroundColor, finished ? null : task.taskTypeForegroundColor)}
            ${task.taskStatusCode === 'ACTIVE' && ['active', 'ready', 'waiting', 'attention', 'actnow'].includes(currentView) ? '' : renderTaskStatusBadge(task)}
            ${priority}
            ${deadline}
            ${waiting}
            ${checklistProgress}
          </span>
        </button>
        ${starControl}
        <button class="task-row-more" type="button" data-task-id="${task.id}" aria-label="More actions for ${encodeAttribute(task.title)}" title="${selectedClass ? 'More actions (F7)' : 'More actions'}"${selectedClass ? ' aria-keyshortcuts="F7"' : ''} aria-haspopup="menu" aria-controls="task-action-menu" aria-expanded="false">
          <span aria-hidden="true">&hellip;</span>
        </button>
      </div>
    `
  }

  function renderTaskList() {
    const query = getTaskSearchQuery()
    const selectedTags = getSelectedTaskTagFilters()
    const taskTypeCode = getTaskListFilterValue('#task-type-filter')
    const taskStatusCode = getTaskListFilterValue('#task-status-filter')
    const taskPriorityCode = getTaskListFilterValue('#task-priority-filter')
    const visibleTasks = getVisibleTasks()

    syncTaskSortControl()
    const hasFilters = query.length > 0
      || selectedTags.length > 0
      || taskTypeCode.length > 0
      || taskStatusCode.length > 0
      || taskPriorityCode.length > 0
    renderTaskFilterSummary()
    $('#task-view').val(currentView)
    $('#task-list-title').text(viewLabels[currentView])
    $('#task-view-description').text(viewDescriptions[currentView])
    const hasViewHelp = currentView === 'attention' || currentView === 'actnow'
    $('#task-list-view-help')
      .prop('hidden', !hasViewHelp)
      .attr('aria-label', `About the ${viewLabels[currentView]} view`)
      .attr('title', viewDescriptions[currentView])
    $('#task-list-header-count').text(`${visibleTasks.length} ${visibleTasks.length === 1 ? 'task' : 'tasks'}`)
    $('#task-export-button').prop('hidden', currentView === 'trash')
    const isFirstRun = hasLoadedDatabaseStatus
      && (Number(databaseStatus.totalTaskCount) || 0) === 0
      && !hasSkippedFirstRunPrompt
    setFirstRunModalOpen(isFirstRun)
    const $activeViewButton = $('.task-view-rail-button')
      .removeClass('is-active is-transition-destination')
      .attr('aria-current', null)
      .filter(`[data-task-view="${currentView}"]`)
      .addClass('is-active')
      .attr('aria-current', 'page')
    if (taskTransitionReveal && taskTransitionReveal.view === currentView) {
      $activeViewButton.addClass('is-transition-destination')
    }

    if (visibleTasks.length === 0) {
      const isFirstRunEmptyState = !hasFilters
        && currentView === 'active'
        && isFirstRun
      if (isFirstRunEmptyState) {
        $('#task-list').empty()
        syncTaskSelectionUi()
        return
      }

      const isTaskNumber = taskNumberFromQuery(query) !== null
      const title = hasFilters
        ? (isTaskNumber ? 'Go to task' : 'No matching tasks')
        : currentView === 'trash'
          ? 'Trash is empty'
        : currentView === 'actnow'
          ? 'Nothing needs action now'
          : `No ${viewLabels[currentView].toLowerCase()} tasks`
      const detail = hasFilters
        ? (isTaskNumber ? `Press Enter to find ${query} across all lists and views.` : 'Adjust the search or filters')
        : currentView === 'trash'
          ? 'Tasks moved to Trash appear here. You can restore them whenever you need them.'
        : currentView === 'actnow'
          ? 'Urgent or overdue work appears here when it is not waiting'
          : 'Create a task or switch view'

      $('#task-list').html(`
        <div class="empty-list" role="status">
          <strong>${encodeText(title)}</strong>
          <span>${encodeText(detail)}</span>
        </div>
      `)
      syncTaskSelectionUi()
      return
    }

    if (currentView === 'attention' || currentView === 'actnow') {
      $('#task-list').html(renderAttentionTaskGroups(visibleTasks))
    } else if (currentView === 'starred') {
      const activeStarredTasks = visibleTasks.filter(function (task) { return !isFinishedTask(task) })
      const finishedStarredTasks = visibleTasks.filter(isFinishedTask)
      const finishedMarkup = finishedStarredTasks.length === 0
        ? ''
        : `
          <button id="starred-finished-toggle" class="task-list-group-toggle" type="button" aria-expanded="${String(starredFinishedExpanded)}">
            <span class="fluent-icon" aria-hidden="true">${starredFinishedExpanded ? '&#xE70D;' : '&#xE76C;'}</span>
            <span>Finished</span>
            <span class="task-list-group-count">${finishedStarredTasks.length}</span>
          </button>
          <div class="task-list-group" ${starredFinishedExpanded ? '' : 'hidden'}>
            ${finishedStarredTasks.map(renderTaskRowShell).join('')}
          </div>
        `

      $('#task-list').html(`
        <div class="task-list-group task-list-group-active">
          ${activeStarredTasks.map(renderTaskRowShell).join('')}
        </div>
        ${finishedMarkup}
      `)
    } else {
      $('#task-list').html(visibleTasks.map(renderTaskRowShell).join(''))
    }

    syncTaskSelectionUi()
  }

  function getRenderedTaskIds() {
    return $('#task-list .task-row').map(function () {
      return Number($(this).attr('data-task-id'))
    }).get().filter(function (taskId) {
      return Number.isSafeInteger(taskId) && taskId > 0
    })
  }

  function syncTaskSelectionUi() {
    const renderedTaskIds = getRenderedTaskIds()
    const renderedTaskIdSet = new Set(renderedTaskIds)
    Array.from(selectedTaskIds).forEach(function (taskId) {
      if (!renderedTaskIdSet.has(taskId)) {
        selectedTaskIds.delete(taskId)
      }
    })

    const selectedCount = selectedTaskIds.size
    const allRenderedSelected = renderedTaskIds.length > 0
      && renderedTaskIds.every(function (taskId) { return selectedTaskIds.has(taskId) })
    const someRenderedSelected = renderedTaskIds.some(function (taskId) {
      return selectedTaskIds.has(taskId)
    })
    const isTrashView = currentView === 'trash'
    const renderedTaskCount = renderedTaskIds.length
    const hasRenderedTasks = renderedTaskCount > 0

    $('.workspace-shell').toggleClass('is-task-selection-mode', isTaskSelectionMode)
    $('#task-selection-bar').prop('hidden', !isTaskSelectionMode)
    $('#task-list-header-count')
      .text(isTaskSelectionMode
        ? `${selectedCount} selected`
        : `${renderedTaskCount} ${renderedTaskCount === 1 ? 'task' : 'tasks'}`)
      .toggleClass('is-selection-count', isTaskSelectionMode)
    $('#task-select-mode-button')
      .attr('aria-pressed', String(isTaskSelectionMode))
      .attr('title', isTaskSelectionMode ? 'Done selecting (F6)' : 'Select tasks (F6)')
      .prop('hidden', !hasRenderedTasks)
      .find('.task-select-mode-label')
      .text(isTaskSelectionMode ? 'Done selecting' : 'Select tasks')
    $('#task-selection-coachmark').prop(
      'hidden',
      !hasLoadedLayoutPreference
        || layoutPreference.taskSelectionCoachmarkSeen
        || isTaskSelectionMode
        || !hasRenderedTasks)
    $('#task-select-all')
      .prop('checked', allRenderedSelected)
      .prop('indeterminate', someRenderedSelected && !allRenderedSelected)
      .prop('disabled', renderedTaskIds.length === 0)
    $('#task-bulk-star, #task-bulk-unstar')
      .prop('hidden', isTrashView)
      .prop('disabled', selectedCount === 0)
    $('#task-bulk-restore')
      .prop('hidden', !isTrashView)
      .prop('disabled', selectedCount === 0)
    $('#task-bulk-trash')
      .prop('hidden', isTrashView)
      .prop('disabled', selectedCount === 0)
    $('#task-bulk-move-list')
      .prop('hidden', isTrashView || taskLists.length < 2)
      .prop('disabled', selectedCount === 0 || taskLists.length < 2)
    $('#task-bulk-delete-permanently')
      .prop('hidden', !isTrashView)
      .prop('disabled', selectedCount === 0)

    const cancelledTaskCount = currentView === 'all'
      ? tasks.filter(function (task) { return task.taskStatusCode === 'CANCELLED' }).length
      : 0
    const availableViewActionCount = isTrashView
      ? tasks.length
      : cancelledTaskCount
    const canShowViewOverflow = !isTaskSelectionMode
      && availableViewActionCount > 0
      && (isTrashView || currentView === 'all')
    const viewActionLabel = `More ${viewLabels[currentView]} actions`

    $('#task-view-overflow-button')
      .prop('hidden', !canShowViewOverflow)
      .prop('disabled', false)
      .attr('aria-label', viewActionLabel)
      .attr('title', viewActionLabel)
    $('#task-view-move-cancelled')
      .prop('hidden', currentView !== 'all')
      .prop('disabled', cancelledTaskCount === 0)
      .find('span:last')
      .text(`Move all cancelled to Trash (${cancelledTaskCount})`)
    $('#trash-empty-button').prop('hidden', !isTrashView)

    if (!canShowViewOverflow || availableViewActionCount === 0) {
      setTaskViewOverflowMenuOpen(false, false)
    }

    $('.task-row-shell').each(function () {
      const taskId = Number($(this).attr('data-task-id'))
      $(this)
        .toggleClass('is-bulk-selected', selectedTaskIds.has(taskId))
        .find('.task-row-select')
        .prop('checked', selectedTaskIds.has(taskId))
    })
  }

  function acknowledgeTaskSelectionCoachmark() {
    if (layoutPreference.taskSelectionCoachmarkSeen) {
      return
    }

    layoutPreference.taskSelectionCoachmarkSeen = true
    $('#task-selection-coachmark').prop('hidden', true)
    saveLayoutPreference()
  }

  function enterTaskSelectionMode(taskId) {
    closeTaskActionMenu()
    acknowledgeTaskSelectionCoachmark()
    isTaskSelectionMode = true
    if (Number.isSafeInteger(taskId) && taskId > 0) {
      selectedTaskIds.add(taskId)
    }
    syncTaskSelectionUi()
  }

  function exitTaskSelectionMode() {
    isTaskSelectionMode = false
    selectedTaskIds.clear()
    syncTaskSelectionUi()
  }

  function toggleTaskSelection(taskId, isSelected) {
    if (isSelected) {
      selectedTaskIds.add(taskId)
    } else {
      selectedTaskIds.delete(taskId)
    }
    syncTaskSelectionUi()
  }

  function getVisibleTaskActionMenuItems() {
    return $('#task-action-menu .task-action-menu-item').filter(function () {
      return !this.hidden && !this.disabled
    }).toArray()
  }

  function closeTaskActionMenu(options) {
    const shouldRestoreFocus = options && options.restoreFocus === true
    const returnTarget = activeTaskActionMenuReturnFocus || activeTaskActionMenuAnchor
    activeTaskActionMenuId = null
    activeTaskActionMenuAnchor = null
    activeTaskActionMenuReturnFocus = null
    $('#task-action-menu').prop('hidden', true)
    $('.task-row-more, #task-detail-context-menu-button').attr('aria-expanded', 'false')
    if (shouldRestoreFocus) {
      if (returnTarget === 'EDITOR'
        && isEditorReady
        && window.Editor
        && typeof window.Editor.focus === 'function') {
        window.Editor.focus()
      } else if (returnTarget
        && returnTarget.isConnected
        && !returnTarget.closest('[hidden], [inert]')
        && !returnTarget.disabled
        && getComputedStyle(returnTarget).display !== 'none') {
        returnTarget.focus()
      }
    }
  }

  function openTaskActionMenu(taskId, anchor, options) {
    const task = tasks.find(function (item) { return item.id === taskId })
      || (currentTask && currentTask.id === taskId ? currentTask : null)
    if (!task || !anchor) {
      return
    }

    const editorHost = document.getElementById('editor-host')
    const returnToEditor = Boolean(
      options
      && options.returnFocusToOrigin
      && isEditorReady
      && window.Editor
      && editorHost
      && document.activeElement
      && editorHost.contains(document.activeElement))
    activeTaskActionMenuId = taskId
    activeTaskActionMenuAnchor = anchor
    activeTaskActionMenuReturnFocus = returnToEditor
      ? 'EDITOR'
      : ((options && options.returnFocusElement) || anchor)
    const isInTrash = !!task.deletedAt
    const isCurrent = !!(currentTask && currentTask.id === taskId)
    const isFinal = task.taskStatusCode === 'COMPLETED' || task.taskStatusCode === 'CANCELLED'
    const isActive = !isInTrash && !isFinal
    const canSaveCurrent = isCurrent && !isInTrash && isTaskEditable(currentTask) && hasUnsavedChanges()
    const hasWaiting = isActive && (isCurrent
      ? Boolean(getCurrentWaitingLabel())
      : Boolean((task.activeWaitingForLabel || '').toString().trim()))
    const canReopen = !isInTrash && isFinal
    const canMoveList = !isInTrash && taskLists.length >= 2
    const canSelect = !isTaskSelectionMode
    const hasLifecycleGroup = canSaveCurrent || isActive || canReopen
    const hasOrganizeGroup = !isInTrash || canSelect || isInTrash
    const hasDangerGroup = true

    const menu = $('#task-action-menu')
    menu.find('[data-task-action="save"]')
      .prop('hidden', !canSaveCurrent)
      .prop('disabled', !canSaveCurrent)
    menu.find('[data-task-action="complete"]')
      .prop('hidden', !isActive)
      .prop('disabled', !isActive)
    menu.find('[data-task-action="clear-waiting"]')
      .prop('hidden', !hasWaiting)
      .prop('disabled', !hasWaiting)
    menu.find('[data-task-action="reopen"]')
      .prop('hidden', !canReopen)
      .prop('disabled', !canReopen)
    menu.find('[data-task-action="cancel"]')
      .prop('hidden', !isActive)
      .prop('disabled', !isActive)
    const starAction = menu.find('[data-task-action="toggle-star"]')
    starAction
      .prop('hidden', isInTrash)
      .prop('disabled', isInTrash)
    starAction.find('.fluent-icon').html(task.isStarred ? '&#xE735;' : '&#xE734;')
    starAction.find('.task-action-label').text(task.isStarred ? 'Unstar task' : 'Star task')
    menu.find('[data-task-action="move-list"]')
      .prop('hidden', !canMoveList)
      .prop('disabled', !canMoveList)
    menu.find('[data-task-action="select"]')
      .prop('hidden', !canSelect)
      .prop('disabled', !canSelect)
    menu.find('[data-task-action="restore"]')
      .prop('hidden', !isInTrash)
      .prop('disabled', !isInTrash)
    menu.find('[data-task-action="trash"]')
      .prop('hidden', isInTrash)
      .prop('disabled', isInTrash)
    menu.find('[data-task-action="delete-permanently"]')
      .prop('hidden', !isInTrash)
      .prop('disabled', !isInTrash)
    menu.find('[data-task-menu-divider="organize"]')
      .prop('hidden', !(hasLifecycleGroup && hasOrganizeGroup))
    menu.find('[data-task-menu-divider="danger"]')
      .prop('hidden', !(hasOrganizeGroup && hasDangerGroup))

    $('.task-row-more, #task-detail-context-menu-button').attr('aria-expanded', 'false')
    if ($(anchor).is('.task-row-more, #task-detail-context-menu-button')) {
      $(anchor).attr('aria-expanded', 'true')
    }
    menu.prop('hidden', false)

    const anchorRect = anchor.getBoundingClientRect()
    const menuElement = menu[0]
    const menuWidth = menuElement.offsetWidth
    const menuHeight = menuElement.offsetHeight
    const left = Math.max(12, Math.min(window.innerWidth - menuWidth - 12, anchorRect.right - menuWidth))
    const spaceBelow = window.innerHeight - anchorRect.bottom - 12
    const top = spaceBelow >= menuHeight || anchorRect.top < menuHeight + 12
      ? Math.max(12, Math.min(window.innerHeight - menuHeight - 12, anchorRect.bottom + 6))
      : Math.max(12, anchorRect.top - menuHeight - 6)
    menu.css({ left: `${left}px`, top: `${top}px` })
    const items = getVisibleTaskActionMenuItems()
    if (items.length > 0) {
      items[0].focus()
    }
  }

  async function runTaskLifecycleFromMenu(taskId, type) {
    if (currentTask && currentTask.id === taskId) {
      if (type === 'task.cancel') {
        await runCancelButtonAction()
      } else {
        await runCompleteButtonAction()
      }
      return
    }

    if (shouldStayInViewOnFinish(type)) {
      const rowTask = tasks.find(function (item) { return item.id === taskId })
      const waitingLabel = String((rowTask && rowTask.activeWaitingForLabel) || '').trim()
      if (type === 'task.complete' && waitingLabel) {
        const choice = await showCompleteWaitDialog(waitingLabel)
        closeCompleteWaitDialog()
        if (choice !== 'clear') {
          setStatus('Task remains active', 'ready')
          return
        }
      }

      await trackAppActivity(async function () {
        const wasDirty = hasUnsavedChanges()
        clearTaskTransitionReveal(false)
        await sendBridgeMessage(type, { id: taskId })
        await loadTasks({ keepSelection: true })
        if (!currentTask) {
          await selectFirstAvailableTask()
        }
        showLifecycleUndo({
          taskId,
          actionType: type,
          previousWaitingLabel: waitingLabel || null
        })
        setStatus(
          wasDirty ? 'Unsaved changes' : (type === 'task.cancel' ? 'Task cancelled' : 'Task completed'),
          wasDirty ? 'dirty' : 'saved')
      })
      return
    }

    if (!await allowContextSwitch()) {
      return
    }

    if (type === 'task.complete') {
      const rowTask = tasks.find(function (item) { return item.id === taskId })
      const waitingLabel = String((rowTask && rowTask.activeWaitingForLabel) || '').trim()
      if (waitingLabel) {
        const choice = await showCompleteWaitDialog(waitingLabel)
        closeCompleteWaitDialog()
        if (choice !== 'clear') {
          setStatus('Task remains active', 'ready')
          return
        }
      }
    }

    await trackAppActivity(async function () {
      const updatedTask = await sendBridgeMessage(type, { id: taskId })
      selectViewForTask(updatedTask)
      beginTaskTransitionReveal(updatedTask)
      await renderTaskEditor(updatedTask)
      await loadTasks({
        keepSelection: true,
        revealTaskId: updatedTask.id
      })
      scheduleTaskTransitionRevealClear()
      setStatus(isTaskEditable(updatedTask) ? 'Loaded' : 'Read only', 'ready')
    })
  }

  async function clearTaskWaitingFromMenu(taskId) {
    const isCurrent = !!(currentTask && currentTask.id === taskId)
    if (isCurrent) {
      const hasSavedWaiting = Boolean(currentTask.activeWaitingFor && describeWaiting(currentTask.activeWaitingFor))
      if (isTaskEditable(currentTask) && hasUnsavedChanges()) {
        $('#waiting-text').val('')
        syncWaitingClearButton()
        if (!hasSavedWaiting && !hasUnsavedChanges()) {
          isDirty = false
          setStatus('Loaded', 'ready')
          return
        }
        markDirty()
        await saveTask()
        return
      }

      if (!hasSavedWaiting) {
        $('#waiting-text').val('')
        syncWaitingClearButton()
        return
      }

      await trackAppActivity(async function () {
        const updatedTask = await sendBridgeMessage('task.waiting.clear', { id: taskId })
        const switchedOperationalView = currentView === 'waiting'
        if (switchedOperationalView) {
          currentView = 'ready'
        }
        refreshCurrentTaskWithoutEditor(updatedTask, { skipTaskListRender: true })
        await loadTimeline(updatedTask.id)
        await loadTasks({
          keepSelection: true,
          revealTaskId: switchedOperationalView ? updatedTask.id : null,
          focusRevealRow: false
        })
        setStatus('Waiting cleared', 'saved')
      })
      return
    }

    if (currentView === 'waiting') {
      if (!await allowContextSwitch()) {
        return
      }

      await trackAppActivity(async function () {
        const updatedTask = await sendBridgeMessage('task.waiting.clear', { id: taskId })
        currentView = 'ready'
        await renderTaskEditor(updatedTask)
        await loadTasks({
          keepSelection: true,
          revealTaskId: updatedTask.id
        })
        setStatus('Waiting cleared', 'saved')
      })
      return
    }

    await trackAppActivity(async function () {
      const wasDirty = hasUnsavedChanges()
      await sendBridgeMessage('task.waiting.clear', { id: taskId })
      await loadTasks({ keepSelection: true })
      setStatus(wasDirty ? 'Unsaved changes' : 'Waiting cleared', wasDirty ? 'dirty' : 'saved')
    })
  }

  function dismissTrashUndo() {
    if (trashUndoTimer) {
      window.clearTimeout(trashUndoTimer)
      trashUndoTimer = null
    }
    lastTrashedTaskIds = []
    lastTaskListMove = null
    lastLifecycleUndo = null
    $('#task-undo-toast').prop('hidden', true)
  }

  function showTrashUndo(taskIds) {
    dismissTrashUndo()
    lastTrashedTaskIds = taskIds.slice()
    lastTaskListMove = null
    const count = taskIds.length
    $('#task-undo-message').text(count === 1 ? 'Task moved to Trash' : `${count} tasks moved to Trash`)
    $('#task-undo-toast').prop('hidden', false)
    trashUndoTimer = window.setTimeout(dismissTrashUndo, 15000)
  }

  function showLifecycleUndo(undoEntry) {
    dismissTrashUndo()
    lastLifecycleUndo = undoEntry
    const message = undoEntry.actionType === 'task.cancel' ? 'Task cancelled' : 'Task completed'
    $('#task-undo-message').text(message)
    $('#task-undo-toast').prop('hidden', false)
    trashUndoTimer = window.setTimeout(dismissTrashUndo, 15000)
  }

  async function undoTaskLifecycle() {
    if (!lastLifecycleUndo || !lastLifecycleUndo.taskId) {
      return
    }

    const undoEntry = lastLifecycleUndo
    dismissTrashUndo()

    await trackAppActivity(async function () {
      let reopenedTask = await sendBridgeMessage('task.reopen', { id: undoEntry.taskId })
      if (undoEntry.previousWaitingLabel) {
        reopenedTask = await sendBridgeMessage('task.waiting.add', {
          taskId: undoEntry.taskId,
          label: undoEntry.previousWaitingLabel
        })
      }
      closeTaskActionMenu()
      exitTaskSelectionMode()
      const wasCurrentTask = Boolean(currentTask && currentTask.id === undoEntry.taskId)
      const currentWasDirty = Boolean(currentTask && !wasCurrentTask && hasUnsavedChanges())
      await loadTasks({ keepSelection: true })
      const isNavigableNow = getNavigableTasks().some(function (item) {
        return item.id === undoEntry.taskId
      })
      if (wasCurrentTask) {
        if (isNavigableNow) {
          await renderTaskEditor(reopenedTask)
          focusTaskRow(reopenedTask.id)
        } else {
          currentTask = null
          await selectFirstAvailableTask()
        }
      } else if (isNavigableNow && !currentWasDirty) {
        if (await selectTask(undoEntry.taskId)) {
          focusTaskRow(undoEntry.taskId)
        }
      }
      setStatus(currentWasDirty ? 'Unsaved changes' : 'Task reopened', currentWasDirty ? 'dirty' : 'saved')
    })
  }

  async function selectFirstAvailableTask() {
    const firstTask = getNavigableTasks()[0]
    if (!firstTask) {
      renderEmptyEditor()
      focusTaskList()
      return
    }

    if (await selectTask(firstTask.id)) {
      focusTaskRow(firstTask.id)
    }
  }

  async function setTaskStarred(taskId, isStarred) {
    const task = await sendBridgeMessage('task.star.set', {
      id: taskId,
      isStarred
    })
    if (currentTask?.id === taskId) {
      // Starring persists independently of the fields and body being edited.
      currentTask.isStarred = task.isStarred
      currentTask.starredAt = task.starredAt
    }

    await loadTasks({ keepSelection: true })
    if (hasUnsavedChanges()) return
    if (currentTask && currentTask.id === taskId
      && !tasks.some(function (item) { return item.id === taskId })) {
      currentTask = null
      await selectFirstAvailableTask()
    }
    setStatus(isStarred ? 'Task starred' : 'Star removed', 'saved')
  }

  async function setSelectedTasksStarred(isStarred) {
    const taskIds = Array.from(selectedTaskIds)
    if (taskIds.length === 0) {
      return
    }

    await sendBridgeMessage('task.star.setMany', {
      taskIds,
      isStarred
    })
    exitTaskSelectionMode()
    await loadTasks({ keepSelection: true })
    if (currentTask && !tasks.some(function (task) { return task.id === currentTask.id })) {
      currentTask = null
      await selectFirstAvailableTask()
    }
    setStatus(isStarred ? 'Tasks starred' : 'Stars removed', 'saved')
  }

  async function moveTasksToTrash(taskIds) {
    if (!taskIds.length) {
      return
    }

    await sendBridgeMessage('task.trash', { taskIds })
    closeTaskActionMenu()
    exitTaskSelectionMode()
    if (currentTask && taskIds.includes(currentTask.id)) {
      currentTask = null
    }
    await loadTasks({ keepSelection: true })
    if (!currentTask) {
      await selectFirstAvailableTask()
    }
    showTrashUndo(taskIds)
    setStatus(taskIds.length === 1 ? 'Task moved to Trash' : 'Tasks moved to Trash', 'saved')
  }

  async function restoreTasks(taskIds, options) {
    if (!taskIds.length) {
      return
    }

    await sendBridgeMessage('task.trash.restore', { taskIds })
    closeTaskActionMenu()
    exitTaskSelectionMode()
    dismissTrashUndo()

    if (options && options.openRestoredTask && taskIds.length === 1) {
      const restoredTask = await sendBridgeMessage('task.get', { id: taskIds[0] })
      currentView = getViewForTask(restoredTask)
      currentTask = restoredTask
      await renderTaskEditor(restoredTask)
      await loadTasks({ keepSelection: true })
      focusTaskRow(restoredTask.id)
    } else {
      if (currentTask && taskIds.includes(currentTask.id)) {
        currentTask = null
      }
      await loadTasks({ keepSelection: true })
      if (!currentTask) {
        await selectFirstAvailableTask()
      }
    }

    setStatus(taskIds.length === 1 ? 'Task restored' : 'Tasks restored', 'saved')
  }

  async function deleteTasksPermanently(taskIds, confirmation) {
    if (!taskIds.length) {
      return
    }

    const dialog = confirmation || {}
    const confirmed = await showConfirmationDialog(
      dialog.title || (taskIds.length === 1 ? 'Delete task permanently?' : `Delete ${taskIds.length} tasks permanently?`),
      dialog.message || 'This removes the selected task data, attachments, history, and relationships. This cannot be undone.',
      dialog.confirmText || 'Delete permanently')
    if (!confirmed) {
      return
    }

    await sendBridgeMessage('task.trash.delete', { taskIds })
    closeTaskActionMenu()
    exitTaskSelectionMode()
    if (currentTask && taskIds.includes(currentTask.id)) {
      currentTask = null
    }
    await loadTasks({ keepSelection: true })
    if (!currentTask) {
      await selectFirstAvailableTask()
    }
    setStatus(taskIds.length === 1 ? 'Task deleted permanently' : 'Tasks deleted permanently', 'saved')
  }

  function emptyTrash() {
    const taskIds = tasks.map(function (task) { return task.id })
    if (!taskIds.length) {
      return Promise.resolve()
    }

    setTaskViewOverflowMenuOpen(false, false)
    const taskLabel = taskIds.length === 1 ? 'task' : 'tasks'
    return deleteTasksPermanently(taskIds, {
      title: `Permanently delete ${taskIds.length} ${taskLabel}?`,
      message: `This permanently deletes all ${taskIds.length} ${taskLabel} in Trash, including items hidden by current search or filters. Their attachments, history, and relationships will also be removed. This cannot be undone.`,
      confirmText: 'Empty Trash'
    })
  }

  async function moveViewTasksToTrash(taskIds, kindLabel) {
    if (!taskIds.length || currentView === 'trash') {
      return
    }

    const viewLabel = viewLabels[currentView]
    const taskLabel = taskIds.length === 1 ? 'task' : 'tasks'
    setTaskViewOverflowMenuOpen(false, false)
    const confirmed = await showConfirmationDialog(
      `Move ${taskIds.length} ${kindLabel} ${taskLabel} to Trash?`,
      `This moves all ${taskIds.length} ${kindLabel} ${taskLabel} in ${viewLabel} to Trash, including items hidden by current search, filters, or collapsed groups. You can undo immediately or restore them from Trash.`,
      'Move to Trash')
    if (!confirmed) {
      return
    }

    await moveTasksToTrash(taskIds)
  }

  function moveAllCancelledTasksToTrash() {
    if (currentView !== 'all') {
      return Promise.resolve()
    }

    return moveViewTasksToTrash(
      tasks
        .filter(function (task) { return task.taskStatusCode === 'CANCELLED' })
        .map(function (task) { return task.id }),
      'cancelled')
  }

  function setTaskViewOverflowMenuOpen(isOpen, shouldFocus) {
    const cancelledTaskCount = currentView === 'all'
      ? tasks.filter(function (task) { return task.taskStatusCode === 'CANCELLED' }).length
      : 0
    const canOpen = !isTaskSelectionMode
      && (currentView === 'trash'
        ? tasks.length > 0
        : currentView === 'all' && cancelledTaskCount > 0)
    const nextOpen = !!isOpen && canOpen
    $('#task-view-overflow-menu').prop('hidden', !nextOpen)
    $('#task-view-overflow-button').attr('aria-expanded', String(nextOpen))
    if (nextOpen && shouldFocus) {
      $('#task-view-overflow-menu')
        .find('.task-view-overflow-menu-item:not([hidden]):not(:disabled)')
        .first()
        .trigger('focus')
    }
  }

  function focusTaskRow(taskId) {
    $(`#task-list .task-row[data-task-id="${taskId}"]`).trigger('focus')
  }

  function revealTaskRow(taskId, shouldFocus) {
    const taskList = document.querySelector('#task-list')
    const taskRow = document.querySelector(`#task-list .task-row[data-task-id="${taskId}"]`)
    if (!taskList || !taskRow) {
      return false
    }

    // Focus now. Only the scroll calculation needs to wait for layout.
    if (shouldFocus !== false) taskRow.focus({ preventScroll: true })
    const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches
    window.requestAnimationFrame(function () {
      if (!taskRow.isConnected) return
      const listBox = taskList.getBoundingClientRect()
      const rowBox = taskRow.getBoundingClientRect()
      const centeredTop = taskList.scrollTop
        + (rowBox.top - listBox.top)
        - ((taskList.clientHeight - rowBox.height) / 2)
      const maximumTop = Math.max(0, taskList.scrollHeight - taskList.clientHeight)
      const targetTop = Math.max(0, Math.min(maximumTop, centeredTop))

      taskList.scrollTo({
        top: targetTop,
        left: taskList.scrollLeft,
        behavior: reduceMotion ? 'auto' : 'smooth'
      })
    })

    return true
  }

  function ensureTaskVisibleForTransition(taskId) {
    const isVisible = function () {
      return getVisibleTasks().some(function (task) {
        return task.id === taskId
      })
    }

    if (isVisible()) {
      return true
    }

    if (getTaskSearchQuery()) {
      $('#task-search').val('')
      renderTaskList()
    }

    if (isVisible()) {
      return true
    }

    $('#task-tag-filter').val([]).trigger('change.select2')
    $('#task-type-filter, #task-status-filter, #task-priority-filter').val('')
    setTaskFilterPopoverOpen(false, false)
    renderTaskList()
    return isVisible()
  }

  function focusTaskList() {
    $('#task-list').trigger('focus')
  }

  function focusTaskSearch() {
    searchFocusGeneration += 1
    $('#task-search').trigger('focus').trigger('select')
  }

  function focusTaskSearchWithKey(key) {
    searchFocusGeneration += 1
    const search = $('#task-search')
    const currentValue = search.val().toString()
    search.val(currentValue + key).trigger('input')
    search.trigger('focus')

    const element = search[0]
    if (element && typeof element.setSelectionRange === 'function') {
      const position = element.value.length
      element.setSelectionRange(position, position)
    }
  }

  function isTextEntryKey(event) {
    return event.key.length === 1 && !event.altKey && !event.ctrlKey && !event.metaKey
  }

  function clearSearchAndFocusQueue() {
    $('#task-search').val('')
    if (currentView === 'starred' && currentTask && isFinishedTask(currentTask)) {
      starredFinishedExpanded = true
    }
    renderTaskList()
    if (!currentTask || !revealTaskRow(currentTask.id)) {
      focusTaskList()
    }
  }

  async function submitTaskSearch() {
    const query = getTaskSearchQuery()
    const focusGeneration = searchFocusGeneration
    const taskId = taskNumberFromQuery(query)
    if (taskId === null) {
      return selectVisibleTaskByIndex(0)
    }

    // Resolve the number before asking the user to save or discard any edits.
    const alreadyOpen = currentTask?.id === taskId
    let task = currentTask
    if (!alreadyOpen) {
      const generation = ++taskSelectionGeneration
      try {
        if (taskId < 1 || taskId > 2147483647) {
          throw new Error('Enter a valid task number.')
        }
        task = await sendBridgeMessage('task.get', { id: taskId })
      } catch (error) {
        if (generation === taskSelectionGeneration && query === getTaskSearchQuery()) {
          const message = getErrorMessage(error, 'Could not open task.')
          if ($('#task-list .empty-list').length) {
            $('#task-list .empty-list strong').text(message)
            $('#task-list .empty-list span').text('Check the task number and try again.')
          } else {
            setStatus(message, 'error')
          }
        }
        return
      }
      if (generation !== taskSelectionGeneration || query !== getTaskSearchQuery()) {
        return
      }
      if (!await allowContextSwitch()) {
        return
      }
    }

    $('#task-search').val('')
    if (!alreadyOpen) {
      clearTaskTransitionReveal(false)
    }
    exitTaskSelectionMode()
    if (!tasks.some(item => item.id === taskId)) {
      await loadTaskDestination(task)
    }
    if (currentView === 'starred' && isFinishedTask(task)) {
      starredFinishedExpanded = true
    }
    ensureTaskVisibleForTransition(taskId)
    if (alreadyOpen) {
      renderTaskList()
    } else {
      await renderTaskEditor(task)
    }
    if (focusGeneration === searchFocusGeneration) revealTaskRow(taskId)
  }

  // Follow the displayed group order and skip collapsed rows for both search and arrow keys.
  function selectVisibleTaskByIndex(index, rows = $('#task-list .task-row:visible')) {
    if (!rows.length) {
      return
    }

    const clampedIndex = Math.max(0, Math.min(rows.length - 1, index))
    return selectTaskWithUnsavedCheck(Number(rows[clampedIndex].dataset.taskId))
  }

  function navigateTaskRows(key, target) {
    const rows = $('#task-list .task-row:visible')
    if (key === 'ArrowUp' && target === rows[0]) {
      focusTaskSearch()
      return
    }

    const offset = key === 'ArrowDown' || key === 'ArrowRight' ? 1 : -1
    const currentIndex = rows.index(rows.filter('.is-selected'))
    const fallbackIndex = offset > 0 ? 0 : rows.length - 1
    const nextIndex = currentIndex < 0 ? fallbackIndex : currentIndex + offset

    selectVisibleTaskByIndex(nextIndex, rows)
  }

  function selectTaskWithUnsavedCheck(taskId) {
    if (currentTask && currentTask.id === taskId) {
      taskSelectionGeneration += 1
      focusTaskRow(taskId)
      return Promise.resolve()
    }

    const focusGeneration = searchFocusGeneration
    return allowContextSwitch().then(function (isAllowed) {
      if (!isAllowed) {
        return null
      }

      return selectTask(taskId).then(function (isSelected) {
        if (isSelected && focusGeneration === searchFocusGeneration) {
          focusTaskRow(taskId)
        }
      })
    }).catch(function (error) {
      setStatus(getErrorMessage(error, 'Could not load task'), 'error')
      return null
    })
  }

  function createNewTaskPayload(title) {
    const selectedTaskType = getSelectedLookupItem(lookups.taskTypes)
    const selectedTaskPriority = getSelectedLookupItem(lookups.taskPriorities)
    const bodyFormatCode = getSupportedBodyFormatCode(preferredBodyFormatCode)

    return {
      id: null,
      title,
      taskListId: activeTaskListId || Number($('#new-task-list-select').val()) || null,
      body: '',
      bodyFormatCode,
      taskTypeCode: selectedTaskType ? selectedTaskType.code : '',
      taskPriorityCode: selectedTaskPriority ? selectedTaskPriority.code : '',
      taskSourceCode: null,
      sourceReference: null,
      sourceUrl: null,
      deadline: null,
      activeWaitingForLabel: null,
      tags: []
    }
  }

  async function selectRelatedTaskWithUnsavedCheck(taskId) {
    if (!await allowContextSwitch()) {
      return
    }

    const task = await sendBridgeMessage('task.get', { id: taskId })
    await loadTaskDestination(task)
    await renderTaskEditor(task)
    revealTaskRow(task.id)
    focusTaskRow(task.id)
  }

  async function loadTaskDestination(task) {
    if (!task.deletedAt && activeTaskListId != null && task.taskListId !== activeTaskListId) {
      changeTaskListScope(task.taskListId)
      await saveLayoutPreference()
    }
    selectViewForTask(task)
    renderTaskListOptions()
    await loadTasks({ keepSelection: false })
  }

  function switchTaskView(targetView) {
    if (!Object.hasOwn(viewLabels, targetView) || targetView === currentView) {
      return
    }

    allowContextSwitch().then(function (isAllowed) {
      if (!isAllowed) {
        $('#task-view').val(currentView)
        return
      }

      clearTaskTransitionReveal(false)
      closeTaskActionMenu()
      exitTaskSelectionMode()
      currentView = targetView
      starredFinishedExpanded = false
      syncTaskSortControl()
      renderTaskListOptions()
      // A failed view switch keeps the workspace; only startup failures are fatal.
      loadTasks({ selectFirst: true }).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not load this view'), 'error')
      })
    })
  }

  function getSelectedLookupItem(items) {
    if (!items || !items.length) {
      return null
    }

    return items.find(function (item) {
      return item.isSelected === true
    }) || items[0]
  }

  async function initializeEditor(modeCode, initialContent, initialHtml) {
    if (!window.Editor) {
      throw new Error('Editor service did not load.')
    }

    isEditorReady = false
    setEditorHeightControlEnabled(false)
    $('#save-button').prop('disabled', true)

    const editorMode = modeCode === 'MARKDOWN' ? 'markdown' : 'html'

    const isEditorCurrent = await window.Editor.initialize({
      mode: editorMode,
      selector: '#text-body',
      hostSelector: '#editor-host',
      baseUrl: '/tinymce',
      minHeight: preferredEditorHeight,
      markdownEditType: preferredMarkdownEditType,
      colorScheme: layoutPreference.colorScheme,
      baseFontSize: getFontSizePixels(layoutPreference.fontSize),
      initialContent: initialContent || '',
      initialHtml: initialHtml || '',
      contentStyle:
        `body { color: #202124; font-family: Inter, ui-sans-serif, system-ui, -apple-system, BlinkMacSystemFont, "Segoe UI", sans-serif; font-size: ${getFontSizePixels(layoutPreference.fontSize)}px; line-height: 1.55; }`,
      onPickImage: pickEditorImage,
      onMarkdownEditTypeChanged: handleMarkdownEditTypeChanged,
      onShortcut: handleApplicationShortcut
    })
    // A newer editor request replaced this one. That request owns the editor state.
    if (!isEditorCurrent) {
      return false
    }

    if (typeof window.Editor.setHeight === 'function') {
      window.Editor.setHeight(preferredEditorHeight)
    }

    window.Editor.markClean()
    isEditorReady = true
    setEditorHeightControlEnabled(true)
    applyCurrentTaskEditability()
    return true
  }

  async function initializeEditorForTask(task) {
    const modeCode = getSupportedBodyFormatCode(preferredBodyFormatCode)
    const storedModeCode = task.bodyFormatCode === 'MARKDOWN' ? 'MARKDOWN' : 'HTML'
    const body = getEditorDisplayBody(task.body)

    if (modeCode === 'MARKDOWN' && storedModeCode === 'HTML') {
      return initializeEditor(modeCode, '', body)
    }

    if (modeCode === 'HTML' && storedModeCode === 'MARKDOWN') {
      const renderedHtml = body ? await window.Editor.markdownToHtml(body) : ''
      return initializeEditor(modeCode, renderedHtml, null)
    }

    return initializeEditor(modeCode, body, null)
  }

  function describeWaiting(waitingFor) {
    if (!waitingFor) {
      return ''
    }

    return waitingFor.label || ''
  }

  function getVisibleWaitingLabel() {
    return $('#waiting-text').val().toString().trim()
  }

  function getCurrentWaitingLabel() {
    const visibleWaitingLabel = getVisibleWaitingLabel()
    if (visibleWaitingLabel) {
      return visibleWaitingLabel
    }

    return currentTask && currentTask.activeWaitingFor
      ? describeWaiting(currentTask.activeWaitingFor)
      : ''
  }

  function syncWaitingClearButton() {
    const input = $('#waiting-text')
    const canClear = !input.prop('disabled') && input.val().toString().length > 0
    $('#waiting-clear-button').prop('hidden', !canClear).prop('disabled', !canClear)
  }

  function renderWaitingPanel(task) {
    const waitingFor = task.activeWaitingFor
    const canEditWaiting = isTaskEditable(task)
      && (!task.id || task.taskStatusCode === 'ACTIVE')

    $('#waiting-text').val(waitingFor ? describeWaiting(waitingFor) : '')

    $('#waiting-text').prop('disabled', !canEditWaiting)
    syncWaitingClearButton()
  }

  function setCommentControlsEnabled(isEnabled) {
    $('#comment-text').prop('disabled', !isEnabled)
    $('#comment-add-button').prop('disabled', !isEnabled || addingComment)
  }

  function formatDeadlineLogValue(value) {
    if (!value) return '(none)'
    const dateOnlyMatch = String(value).match(/^(\d{4})-(\d{2})-(\d{2})/)
    const parsed = dateOnlyMatch
      ? new Date(Number(dateOnlyMatch[1]), Number(dateOnlyMatch[2]) - 1, Number(dateOnlyMatch[3]))
      : new Date(value)
    if (Number.isNaN(parsed.getTime())) return value
    return new Intl.DateTimeFormat(undefined, {
      year: 'numeric',
      month: 'numeric',
      day: 'numeric'
    }).format(parsed)
  }

  function getTimelineText(item) {
    if (item.logTypeCode === 'DEADLINE_CHANGED') {
      return `Deadline changed from ${formatDeadlineLogValue(item.oldValue)} to ${formatDeadlineLogValue(item.newValue)}`
    }
    return item.text
  }

  function renderTimeline(items) {
    currentTimelineItems = Array.isArray(items) ? items : []
    const filter = $('#timeline-filter').val() || 'all'
    const timelineItems = currentTimelineItems.filter(function (item) {
      // Keep the stored audit entries; suppress only their repetitive visual rows.
      if (item.logTypeCode === 'COMMENT_ADDED') return false
      return filter === 'all' || (filter === 'comments' ? item.kind === 'comment' : item.kind !== 'comment')
    })

    if (timelineItems.length === 0) {
      $('#timeline-list').html(`<div class="empty-timeline">${filter === 'comments' ? 'No comments yet.' : filter === 'changes' ? 'No changes yet.' : 'No timeline.'}</div>`)
      setTaskOwnedControlsEnabled(!!currentTask?.id && isTaskEditable(currentTask))
      return
    }

    $('#timeline-list').html(timelineItems.map(function (item) {
      const kindLabel = item.kind === 'comment' ? 'Comment' : 'Log'
      const deleteButton = item.canDelete
        ? `<button class="timeline-delete-comment-button" type="button" data-comment-id="${item.id}" aria-label="Delete comment">Delete</button>`
        : ''

      return `
        <article class="timeline-entry timeline-entry-${encodeAttribute(item.kind)}">
          <span class="timeline-kind">${encodeText(kindLabel)}</span>
          <div class="timeline-entry-main">
            <p>${encodeText(getTimelineText(item))}</p>
            <time datetime="${encodeAttribute(item.createdAt)}">${encodeText(formatDateTime(item.createdAt))}</time>
          </div>
          ${deleteButton}
        </article>
      `
    }).join(''))
    setTaskOwnedControlsEnabled(!!currentTask?.id && isTaskEditable(currentTask))
  }

  async function loadTimeline(taskId) {
    if (!taskId) {
      renderTimeline([])
      setCommentControlsEnabled(false)
      return
    }

    const isCurrent = beginDetailRequest('timeline', taskId)
    const items = await sendBridgeMessage('task.timeline.get', {
      taskId
    })
    if (!isCurrent()) return
    renderTimeline(items)
    setTaskOwnedControlsEnabled(isTaskEditable(currentTask))
  }

  function saveCommentChange(type, payload, statusText, onSaved) {
    const taskId = currentTask.id
    const timeline = detailRequests.timeline
    return saveDetail('comments', type, payload, function (items) {
      if (onSaved) onSaved()
      // A concurrent refresh may include changes newer than this write's snapshot.
      // Read both changes together instead of replacing that snapshot blindly.
      if (timeline !== detailRequests.timeline) return loadTimeline(taskId)
      detailRequests.timeline += 1
      renderTimeline(items)
    }, statusText, { refreshQueue: true })
  }

  async function addComment() {
    if (!currentTask?.id || !canMutateCurrentTask() || $('#comment-add-button').prop('disabled')) {
      return
    }

    const taskId = currentTask.id
    const generation = taskEditorLoadGeneration
    const revision = commentDraftRevision
    const commentText = $('#comment-text').val().toString().trim()
    if (!commentText) {
      $('#comment-text').addClass('is-invalid').trigger('focus')
      setStatus('Comment is required', 'error')
      return
    }

    $('#comment-text').removeClass('is-invalid')
    addingComment = true
    $('#comment-add-button').prop('disabled', true).text('Adding')
    try {
      await saveCommentChange('task.comment.create', { commentText }, 'Comment added', function () {
        if (revision === commentDraftRevision) $('#comment-text').val('')
      })
    } finally {
      if (isCurrentTaskEditor(taskId, generation)) {
        addingComment = false
        $('#comment-add-button').prop('disabled', $('#comment-text').prop('disabled')).text('Add comment')
      }
    }
  }

  async function deleteComment(commentId) {
    if (!currentTask?.id || !commentId || !canMutateCurrentTask()) return
    await saveCommentChange('task.comment.delete', { commentId }, 'Comment deleted')
  }

  function restoreCurrentLookupFieldValues() {
    if (!currentTask) {
      return
    }

    $('#task-type').val(currentTask.taskTypeCode || '')
    $('#task-list-owner').val(String(currentTask.taskListId || ''))
    $('#task-priority').val(currentTask.taskPriorityCode || '')
    $('#task-source').val(currentTask.taskSourceCode || '')
    setTaskTags(currentTask.tags || [])
    $('#editor-mode').val(getSupportedBodyFormatCode(preferredBodyFormatCode))
  }

  async function refreshLookupDependentUi() {
    lookups = await sendBridgeMessage('task.lookups.get', {})
    renderLookups()
    restoreCurrentLookupFieldValues()

    await loadTasks({ keepSelection: true })

    if (currentTask && currentTask.id) {
      await loadRelationships(currentTask.id)
    }

    if (currentTask && currentTask.id && !hasUnsavedChanges()) {
      const task = await sendBridgeMessage('task.get', {
        id: currentTask.id
      })
      refreshCurrentTaskWithoutEditor(task)
    }
  }

  async function resetAllLookupColors() {
    if (!await showConfirmationDialog(
      'Reset all colors?',
      'Replace customized colors on all standard task types, priorities, and statuses with the shipped defaults? Custom values and other settings will stay unchanged.',
      'Reset all colors')) {
      return
    }

    const button = $('#lookup-reset-all-colors-button')
    button.prop('disabled', true).attr('aria-busy', 'true')
    $('#lookup-reset-all-colors-status').text('Resetting colors...')
    try {
      lookupSettings = await sendBridgeMessage('lookup.settings.colors.reset', {})
      renderLookupSettings()
      await refreshLookupDependentUi()
      $('#lookup-reset-all-colors-status').text('All standard colors restored.')
    } catch (error) {
      $('#lookup-reset-all-colors-status').text(error.message || 'Could not reset colors.')
    } finally {
      button.prop('disabled', false).removeAttr('aria-busy')
    }
  }

  async function saveLookupEdit() {
    const code = $('#lookup-edit-code').val().toString().trim()
    const name = $('#lookup-edit-name').val().toString().trim()
    const item = editingLookupCode ? findActiveLookupItem(editingLookupCode) : null

    $('#lookup-edit-code, #lookup-edit-name').removeClass('is-invalid')

    if (!editingLookupCode && !code) {
      $('#lookup-edit-code').addClass('is-invalid').trigger('focus')
      $('#lookup-edit-error').text('Code is required.').prop('hidden', false)
      setStatus('Lookup code is required', 'error')
      return
    }

    if (!name) {
      $('#lookup-edit-name').addClass('is-invalid').trigger('focus')
      $('#lookup-edit-error').text('Name is required.').prop('hidden', false)
      setStatus('Lookup name is required', 'error')
      return
    }

    const $button = $('#lookup-edit-save-button')
    $button.prop('disabled', true).text('Saving')
    $('#lookup-edit-cancel-button').prop('disabled', true)

    const payload = {
      group: activeLookupSettingsGroup,
      code: editingLookupCode || code,
      name,
      description: $('#lookup-edit-description').val().toString().trim() || null,
      sortOrder: item ? item.sortOrder : getNextLookupSortOrder(),
      isActive: $('#lookup-edit-is-active').prop('checked'),
      isSelected: $('#lookup-edit-is-selected').prop('checked'),
      backgroundColor: $('#lookup-edit-background-color').val().toString(),
      foregroundColor: $('#lookup-edit-foreground-color').val().toString(),
      reverseName: null
    }

    try {
      lookupSettings = await sendBridgeMessage(editingLookupCode ? 'lookup.settings.update' : 'lookup.settings.create', payload)

      renderLookupSettings()
      renderLookupList()
      closeLookupEdit()
      await refreshLookupDependentUi()
      setStatus('Lookup saved', 'saved')
    } finally {
      $button.prop('disabled', false).text('Save')
      $('#lookup-edit-cancel-button').prop('disabled', false)
    }
  }

  async function deleteLookupEdit() {
    if (!editingLookupCode) {
      return
    }

    const item = findActiveLookupItem(editingLookupCode)
    if (!item || !item.canDelete) {
      $('#lookup-edit-error').text('Only unused custom lookup values can be deleted.').prop('hidden', false)
      setStatus('Lookup value cannot be deleted', 'error')
      return
    }

    if (!await showConfirmationDialog(
      'Delete lookup value?',
      `Delete “${item.name}”? This cannot be undone.`,
      'Delete lookup')) {
      return
    }

    $('#lookup-edit-delete-button, #lookup-edit-save-button, #lookup-edit-cancel-button').prop('disabled', true)

    try {
      lookupSettings = await sendBridgeMessage('lookup.settings.delete', {
        group: activeLookupSettingsGroup,
        code: editingLookupCode
      })

      renderLookupSettings()
      renderLookupList()
      closeLookupEdit()
      await refreshLookupDependentUi()
      setStatus('Lookup deleted', 'saved')
    } finally {
      $('#lookup-edit-delete-button, #lookup-edit-save-button, #lookup-edit-cancel-button').prop('disabled', false)
    }
  }

  function isTaskEditable(task) {
    if (!task) {
      return false
    }

    if (!task.id) {
      return true
    }

    if (task.deletedAt) {
      return false
    }

    if (task.taskStatusCode === 'COMPLETED') {
      return layoutPreference.allowEditingCompletedTasks
    }

    if (task.taskStatusCode === 'CANCELLED') {
      return layoutPreference.allowEditingCancelledTasks
    }

    return true
  }

  function canMutateCurrentTask() {
    if (isTaskEditable(currentTask)) {
      return true
    }

    setStatus(currentTask && currentTask.deletedAt ? 'Restore task to edit' : 'Reopen task to edit', 'ready')
    return false
  }

  function getSelectedControlText(selector, fallback) {
    const selectedOption = document.querySelector(`${selector} option:checked`)
    const value = selectedOption ? selectedOption.textContent.trim() : ''
    return value || fallback
  }

  function renderReadOnlyDetail(label, value, options) {
    const settings = options || {}
    const classNames = ['task-read-only-detail']
    if (settings.isWide) {
      classNames.push('is-wide')
    }

    return `
      <div class="${classNames.join(' ')}">
        <dt>${encodeText(label)}</dt>
        <dd>${settings.html || encodeText(value || '')}</dd>
      </div>
    `
  }

  function renderReadOnlyTaskDetails(task) {
    if (!task) {
      $('#task-read-only-details').empty()
      return
    }

    const tags = (task.tags || []).map(function (tag) {
      return `<span class="task-read-only-tag">${encodeText(tag)}</span>`
    }).join('')
    const details = [
      renderReadOnlyDetail('List', task.taskListName || getSelectedControlText('#task-list-owner', 'No list')),
      renderReadOnlyDetail('Task type', task.taskTypeName || getSelectedControlText('#task-type', 'Not set')),
      renderReadOnlyDetail('Priority', task.taskPriorityName || getSelectedControlText('#task-priority', 'No priority')),
      renderReadOnlyDetail('Deadline', task.deadline ? formatShortDate(task.deadline) : 'No deadline'),
      renderReadOnlyDetail(
        'Waiting for',
        task.activeWaitingFor ? describeWaiting(task.activeWaitingFor) : 'Not waiting'),
      renderReadOnlyDetail(
        'Tags',
        '',
        {
          isWide: true,
          html: tags || '<span class="task-read-only-empty-value">No tags</span>'
        })
    ]

    if ((layoutPreference.showOwner || revealedTaskDetails) && String(task.owner || '').trim()) {
      details.push(renderReadOnlyDetail('Owner', task.owner))
    }

    if ((layoutPreference.showResponsible || revealedTaskDetails) && String(task.responsible || '').trim()) {
      details.push(renderReadOnlyDetail('Responsible', task.responsible))
    }

    if (layoutPreference.showSourceFields || revealedTaskDetails) {
      const sourceName = task.taskSourceName || getSelectedControlText('#task-source', '')
      if (sourceName) {
        details.push(renderReadOnlyDetail('Source', sourceName))
      }
      if (String(task.sourceReference || '').trim()) {
        details.push(renderReadOnlyDetail('Source reference', task.sourceReference))
      }
      if (String(task.sourceUrl || '').trim()) {
        details.push(renderReadOnlyDetail('Source URL', task.sourceUrl, { isWide: true }))
      }
    }

    $('#task-read-only-details').html(`<dl>${details.join('')}</dl>`)
  }

  function syncReadOnlyBodyOverflow() {
    const content = document.getElementById('task-read-only-body-content')
    const toggle = document.getElementById('task-read-only-body-toggle')
    if (!content || !toggle || $('#task-read-only-body').prop('hidden')) {
      return
    }

    const isExpanded = content.classList.contains('is-expanded')
    if (isExpanded) {
      toggle.hidden = false
      return
    }

    toggle.hidden = content.scrollHeight <= content.clientHeight + 1
  }

  function renderReadOnlyTaskBody() {
    const $content = $('#task-read-only-body-content')
    $content.removeClass('is-expanded')
    $('#task-read-only-body-toggle')
      .attr('aria-expanded', 'false')
      .text('Show full body')
      .prop('hidden', true)

    if (!isEditorReady || !window.Editor) {
      $content.html('<p class="task-read-only-empty-value">Loading body…</p>')
      return
    }

    const rawHtml = window.Editor.getHtml()
    const html = typeof window.Editor.sanitizeHtml === 'function'
      ? window.Editor.sanitizeHtml(rawHtml)
      : rawHtml
    $content.html(html || '<p class="task-read-only-empty-value">No body content.</p>')
    window.requestAnimationFrame(syncReadOnlyBodyOverflow)
  }

  function renderReadOnlyTaskReview(task) {
    renderReadOnlyTaskDetails(task)
    renderReadOnlyTaskBody()
  }

  function toggleReadOnlyTaskBody() {
    const $content = $('#task-read-only-body-content')
    const isExpanded = !$content.hasClass('is-expanded')
    $content.toggleClass('is-expanded', isExpanded)
    $('#task-read-only-body-toggle')
      .attr('aria-expanded', String(isExpanded))
      .text(isExpanded ? 'Show less' : 'Show full body')
      .prop('hidden', false)
  }

  function applyCurrentTaskEditability() {
    if (!currentTask) {
      $('#task-read-only-notice').prop('hidden', true)
      $('#task-form').removeClass('is-task-read-only').attr('aria-readonly', null)
      $('#task-editable-details, #task-editable-body').prop('hidden', false)
      $('#task-read-only-details, #task-read-only-body').prop('hidden', true)
      return
    }

    const isEditable = isTaskEditable(currentTask)
    const isInTrash = !!currentTask.deletedAt
    const isCompleted = currentTask.taskStatusCode === 'COMPLETED'
    const stateName = isCompleted ? 'Completed' : 'Cancelled'
    const isReadOnlyFinalTask = !isEditable
      && (isInTrash || isCompleted || currentTask.taskStatusCode === 'CANCELLED')

    $('#task-read-only-notice').prop('hidden', !isReadOnlyFinalTask)
    $('#task-read-only-title').text(isInTrash ? 'Task is in Trash' : `${stateName} task — read only`)
    $('#task-read-only-message').text(
      isInTrash
        ? 'Restore this task before making changes. Its history, relationships, and attachments remain available to review.'
        : 'Reopen this task to make changes. History, relationships, and attachments remain available to review.')
    $('#task-read-only-reopen-button').text(isInTrash ? 'Restore task' : 'Reopen to edit')
    $('#task-form')
      .toggleClass('is-task-read-only', isReadOnlyFinalTask)
      .attr('aria-readonly', isReadOnlyFinalTask ? 'true' : null)
    $('#task-editable-details, #task-editable-body').prop('hidden', isReadOnlyFinalTask)
    $('#task-read-only-details, #task-read-only-body').prop('hidden', !isReadOnlyFinalTask)
    $('#task-form input, #task-form select').prop('disabled', !isEditable)
    $('#save-button')
      .prop('disabled', !isEditable)
      .attr('title', isEditable ? null : (isInTrash ? 'Restore this task to edit it' : 'Reopen this task to edit it'))
    $('#editor-host').attr('aria-readonly', String(!isEditable))

    if (window.Editor && isEditorReady && typeof window.Editor.setReadOnly === 'function') {
      window.Editor.setReadOnly(!isEditable)
    }

    if (isReadOnlyFinalTask) {
      renderReadOnlyTaskReview(currentTask)
    }

    setTaskOwnedControlsEnabled(!!currentTask.id && isEditable)
    renderWaitingPanel(currentTask)
  }

  function renderTaskHeaderAndActions(task) {
    const isSavedTask = !!task.id
    const isInTrash = !!task.deletedAt
    const isFinal = task.taskStatusCode === 'COMPLETED' || task.taskStatusCode === 'CANCELLED'
    const canReopen = isSavedTask && isFinal && !isInTrash
    const canCompleteOrCancel = isSavedTask && !isFinal && !isInTrash
    const waitingLabel = task.activeWaitingFor ? describeWaiting(task.activeWaitingFor) : ''
    const transitionReveal = getTaskTransitionReveal(task)
    const contextLabel = transitionReveal
      ? transitionReveal.headerLabel
      : waitingLabel
        ? `Waiting · ${waitingLabel}`
        : task.taskStatusName || 'Draft'

    $('#task-status-label')
      .text(contextLabel)
      .attr('title', contextLabel)
      .toggleClass('is-waiting-context', !transitionReveal && waitingLabel.length > 0)
      .toggleClass('is-transition-context', !!transitionReveal)
      .toggleClass('is-transition-completed', !!transitionReveal && transitionReveal.kind === 'completed')
      .toggleClass('is-transition-cancelled', !!transitionReveal && transitionReveal.kind === 'cancelled')
      .toggleClass('is-transition-active', !!transitionReveal && transitionReveal.kind === 'active')
    $('#task-id-label')
      .text(isSavedTask ? `#${task.id}` : '')
      .attr('aria-label', isSavedTask ? `Task ID ${task.id}` : 'Task ID')
      .attr('title', isSavedTask ? `Task ID ${task.id}` : 'Task ID')
      .prop('hidden', !isSavedTask)
    $('#complete-button')
      .text(isInTrash ? 'Restore' : (canReopen ? 'Reopen' : 'Complete'))
      .prop('disabled', !(isInTrash || canCompleteOrCancel || canReopen))
    $('#cancel-button')
      .prop('disabled', !canCompleteOrCancel)
      .prop('hidden', isInTrash)
    $('#task-detail-context-menu-button')
      .prop('hidden', !isSavedTask)
      .prop('disabled', !isSavedTask)
    applyCurrentTaskEditability()
  }

  function setTaskOwnedControlsEnabled(isEnabled) {
    $('#timeline-filter').prop('disabled', !currentTask?.id)
    $('#jump-to-comment').prop('hidden', !isEnabled)
    $('#attachment-add-button, #attachment-file').prop('disabled', !isEnabled || addingAttachment)
    $('#checklist-new-text, #checklist-add-button').prop('disabled', !isEnabled)
    $('#relationship-type, #relationship-task, #relationship-add-button').prop('disabled', !isEnabled)
    $('#relationships-list .relationship-delete').prop('disabled', !isEnabled)
    $('#checklist-list .checklist-completed, #checklist-list .checklist-text, #checklist-list .checklist-delete')
      .prop('disabled', !isEnabled)
    $('#checklist-list .checklist-move-up, #checklist-list .checklist-move-down').prop('disabled', !isEnabled)
    if (isEnabled) {
      $('#checklist-list .checklist-row:first .checklist-move-up').prop('disabled', true)
      $('#checklist-list .checklist-row:last .checklist-move-down').prop('disabled', true)
    }
    $('#attachment-list .attachment-delete-button').prop('disabled', !isEnabled)
    $('#timeline-list .timeline-delete-comment-button').prop('disabled', !isEnabled)
    setCommentControlsEnabled(isEnabled)
  }

  function requireSavedTaskId(task) {
    const taskId = Number(task && task.id)
    if (!Number.isSafeInteger(taskId) || taskId <= 0) {
      throw new Error('Task creation did not return a saved task ID.')
    }

    return taskId
  }

  function refreshCurrentTaskWithoutEditor(task, options) {
    const releaseDirtyTracking = suppressDirtyTracking()

    try {
      currentTask = task
      $('#task-title').val(task.title || '')
      $('#task-list-owner').val(String(task.taskListId || ''))
      $('#task-type').val(task.taskTypeCode || '')
      $('#task-priority').val(task.taskPriorityCode || '')
      $('#task-deadline').val(formatDate(task.deadline))
      $('#task-source').val(task.taskSourceCode || '')
      $('#task-source-reference').val(task.sourceReference || '')
      $('#task-source-url').val(task.sourceUrl || '')
      $('#task-owner').val(task.owner || '')
      $('#task-responsible').val(task.responsible || '')
      setTaskTags(task.tags || [])
      $('#editor-mode').val(getSupportedBodyFormatCode(preferredBodyFormatCode))
      $('#task-form input, #task-form select').prop('disabled', false)
      $('#editor-mode').prop('disabled', false)
      renderTaskHeaderAndActions(task)
      if (!(options && options.skipTaskListRender)) {
        renderTaskList()
      }
      setCleanTaskSnapshot()
    } finally {
      releaseDirtyTracking()
    }
  }

  // Check before rendering each asynchronous result, including when a task was closed and reopened.
  function isCurrentTaskEditor(taskId, generation) {
    return generation === taskEditorLoadGeneration && currentTask?.id === taskId
  }

  async function renderTaskEditor(task) {
    const endAppActivity = beginAppActivity()
    // Opening a task directly also replaces any task selection that is still loading.
    const selectionGeneration = ++taskSelectionGeneration
    const releaseDirtyTracking = suppressDirtyTracking()
    // Tell assistive technology (and UI tests) that the form is not ready until the
    // editor, relationships, checklist, attachments and timeline have all loaded.
    taskEditorLoadsInProgress += 1
    $('#task-form').attr('aria-busy', 'true')
    // A load is outdated once another task load starts, or once this task stops being
    // the current task (for example because it was deleted while it was loading).
    // An outdated load stops quietly instead of rendering stale data or failing.
    const loadGeneration = ++taskEditorLoadGeneration
    const isOutdated = function () {
      return !isCurrentTaskEditor(task.id, loadGeneration)
    }

    try {
      addingComment = false
      addingAttachment = false
      $('#attachment-add-button').text('Add file')
      $('#comment-add-button').text('Add comment')
      if (currentTask?.id !== task.id) {
        $('#checklist-new-text, #attachment-file, #comment-text').val('').removeClass('is-invalid')
        renderRelationships([])
        renderChecklist([])
        renderAttachments([])
        renderTimeline([])
        revealedTaskDetails = false
        currentRelationshipCount = 0
        $('#timeline-filter').val('all')
        $('.task-editor-panel').scrollTop(0)
      }
      currentTask = task
      $('#task-form').prop('hidden', false)
      $('#task-empty-details').prop('hidden', true)
      isEditorReady = false
      isDirty = false
      cleanFieldSnapshot = null
      cleanTaskSnapshot = null
      clearValidationState()

      $('#task-title').val(task.title || '')
      $('#task-list-owner').val(String(task.taskListId || ''))
      $('#task-type').val(task.taskTypeCode || '')
      $('#task-priority').val(task.taskPriorityCode || '')
      $('#task-deadline').val(formatDate(task.deadline))
      $('#task-source').val(task.taskSourceCode || '')
      $('#task-source-reference').val(task.sourceReference || '')
      $('#task-source-url').val(task.sourceUrl || '')
      $('#task-owner').val(task.owner || '')
      $('#task-responsible').val(task.responsible || '')
      setTaskTags(task.tags || [])
      $('#editor-mode').val(getSupportedBodyFormatCode(preferredBodyFormatCode))
      renderWaitingPanel(task)
      cleanFieldSnapshot = createCurrentFieldSnapshot()

      $('#task-form input, #task-form select').prop('disabled', false)
      $('#editor-mode').prop('disabled', false)
      renderTaskHeaderAndActions(task)

      // A newer editor request (another task load, or the empty editor) supersedes this
      // one; the editor then reports that it did not become the active editor.
      const isEditorCurrent = await initializeEditorForTask(task)
      if (isOutdated() || !isEditorCurrent) return
      const baselineFields = cleanFieldSnapshot || createCurrentFieldSnapshot()
      cleanTaskSnapshot = baselineFields
        ? buildTaskSnapshot(baselineFields, getEditorBody(), $('#editor-mode').val().toString())
        : createCurrentTaskSnapshot()
      window.Editor.markClean()
      hasUnsavedChanges()
      await loadRelationships(task.id)
      if (isOutdated()) return
      await loadChecklist(task.id)
      if (isOutdated()) return
      await loadAttachments(task.id)
      if (isOutdated()) return
      await loadTimeline(task.id)
      if (isOutdated()) return
      applyCurrentTaskEditability()
      if (!hasUnsavedChanges()) {
        setStatus(task.id && !isTaskEditable(task) ? 'Read only' : task.id ? 'Loaded' : 'Draft', 'ready')
      }
      renderTaskList()
      return selectionGeneration === taskSelectionGeneration
    } catch (error) {
      if (isOutdated()) return
      throw error
    } finally {
      releaseDirtyTracking()
      taskEditorLoadsInProgress = Math.max(0, taskEditorLoadsInProgress - 1)
      if (taskEditorLoadsInProgress === 0) {
        $('#task-form').removeAttr('aria-busy')
      }
      endAppActivity()
    }
  }

  function getEditorBody() {
    return getPersistedEditorBody()
  }

  function getTaskPayload() {
    return {
      id: currentTask && currentTask.id ? currentTask.id : null,
      title: $('#task-title').val().toString().trim(),
      taskListId: Number($('#task-list-owner').val()) || null,
      taskTypeCode: $('#task-type').val().toString(),
      body: isEditorReady ? getEditorBody() : (currentTask ? (currentTask.body || '') : ''),
      bodyFormatCode: isEditorReady
        ? $('#editor-mode').val().toString()
        : (currentTask && currentTask.bodyFormatCode ? currentTask.bodyFormatCode : getSupportedBodyFormatCode(preferredBodyFormatCode)),
      taskPriorityCode: $('#task-priority').val().toString() || null,
      taskSourceCode: $('#task-source').val().toString() || null,
      sourceReference: $('#task-source-reference').val().toString().trim() || null,
      sourceUrl: $('#task-source-url').val().toString().trim() || null,
      owner: $('#task-owner').val().toString().trim() || null,
      responsible: $('#task-responsible').val().toString().trim() || null,
      deadline: $('#task-deadline').val().toString() || null,
      activeWaitingForLabel: $('#waiting-text').val().toString().trim() || null,
      tags: $('#task-tags').val() || []
    }
  }

  async function switchEditorMode() {
    const targetModeCode = $('#editor-mode').val().toString() === 'MARKDOWN' ? 'MARKDOWN' : 'HTML'

    if (!currentTask || !isEditorReady) {
      $('#editor-mode').prop('disabled', true)

      try {
        await saveEditorPreference(targetModeCode)
        $('#editor-mode').val(preferredBodyFormatCode)
        setStatus('Editor preference saved', 'saved')
      } finally {
        $('#editor-mode').prop('disabled', false)
        syncPreferenceControls()
      }

      return
    }

    const activeModeCode = window.Editor.getMode() === 'markdown' ? 'MARKDOWN' : 'HTML'

    if (targetModeCode === activeModeCode) {
      syncPreferenceControls()
      return
    }

    const wasDirty = isDirty
    const releaseDirtyTracking = suppressDirtyTracking()
    isEditorReady = false
    $('#save-button, #editor-mode').prop('disabled', true)
    setStatus('Switching editor', 'ready')

    try {
      const isEditorCurrent = targetModeCode === 'MARKDOWN'
        ? await initializeEditor('MARKDOWN', '', window.Editor.getHtml())
        : await initializeEditor('HTML', window.Editor.getHtml(), null)
      // Another task load or the empty editor replaced the editor while it switched.
      if (!isEditorCurrent) {
        return
      }

      currentTask.bodyFormatCode = targetModeCode
      preferredBodyFormatCode = targetModeCode
      $('#editor-mode').val(targetModeCode)
      $('#editor-mode').prop('disabled', false)

      // The converted body is ready now. Saving a preference must never mark later task edits clean.
      if (wasDirty || !snapshotsMatch(cleanFieldSnapshot, createCurrentFieldSnapshot())) {
        isDirty = true
        setStatus('Unsaved changes', 'dirty')
      } else {
        isDirty = false
        setCleanTaskSnapshot()
        window.Editor.markClean()
        setStatus(currentTask.id ? 'Loaded' : 'Draft', 'ready')
      }
    } catch (error) {
      $('#editor-mode').val(activeModeCode).prop('disabled', false)
      isEditorReady = true
      setStatus(getErrorMessage(error, 'Could not switch editor'), 'error')
      return
    } finally {
      releaseDirtyTracking()
      syncPreferenceControls()
    }

    await saveEditorPreference(targetModeCode)
  }

  function handleMarkdownEditTypeChanged(markdownEditType) {
    saveMarkdownEditTypePreference(markdownEditType).catch(function (error) {
      setStatus(getErrorMessage(error, 'Could not save editor preference'), 'error')
    })
  }

  function loadTasks(options) {
    return trackAppActivity(function () {
      return loadTasksNow(options)
    })
  }

  async function loadTasksNow(options) {
    const keepSelection = options && options.keepSelection
    const selectFirst = options && options.selectFirst
    const revealTaskId = options && Number(options.revealTaskId)
    const focusRevealRow = !options || options.focusRevealRow !== false
    // When views change quickly, an older response can arrive after a newer one.
    // Only the latest load may update the list. The list is marked busy until then.
    const loadGeneration = ++taskListLoadGeneration
    const isOutdated = function () { return loadGeneration !== taskListLoadGeneration }
    $('#task-list').attr('aria-busy', 'true')
    try {
      const loadedTasks = await sendBridgeMessage('task.list', {
        view: currentView,
        taskListId: getEffectiveTaskListId()
      })
      if (isOutdated()) return null
      tasks = loadedTasks
      if (currentView === 'active' && tasks.length === 0) {
        await loadDatabaseStatus()
        if (isOutdated()) return null
      }
      renderTaskList()
    } finally {
      if (!isOutdated()) {
        $('#task-list').removeAttr('aria-busy')
      }
    }

    if (keepSelection && currentTask && currentTask.id) {
      const stillVisible = tasks.some(function (task) {
        return task.id === currentTask.id
      })
      if (stillVisible) {
        if (Number.isSafeInteger(revealTaskId) && revealTaskId === currentTask.id) {
          ensureTaskVisibleForTransition(revealTaskId)
          revealTaskRow(revealTaskId, focusRevealRow)
        }
        return currentTask
      }

      if (Number.isSafeInteger(revealTaskId) && revealTaskId === currentTask.id) {
        throw new Error(`Updated task was not returned by the ${viewLabels[currentView]} view.`)
      }
    }

    if (selectFirst || options?.listPosition) {
      const position = options.listPosition
      const rows = $('#task-list .task-row:visible')
      const target = position?.taskId
        ? rows.filter(`[data-task-id="${position.taskId}"]`)[0] || rows[0]
        : rows[0]
      if (!target) {
        renderEmptyEditor()
        focusTaskList()
        return null
      }

      const id = Number(target.dataset.taskId)
      if (!await selectTask(id) || isOutdated() || currentTask?.id !== id) return null
      if (!position) {
        focusTaskRow(id)
        return currentTask
      }

      // Loading the editor rebuilds the queue. Focus the new row without losing the saved scroll offset.
      const queue = document.getElementById('task-list')
      const row = queue.querySelector('.task-row.is-selected')
      queue.scrollTop = position.scrollTop || 0
      if (row) {
        row.focus({ preventScroll: true })
        row.scrollIntoView({ block: 'nearest' })
      } else {
        focusTaskList()
      }
      return currentTask
    }

    renderTaskList()
    return null
  }

  async function selectTask(id) {
    if (taskTransitionReveal && taskTransitionReveal.taskId !== Number(id)) {
      clearTaskTransitionReveal(false)
    }

    // When tasks are selected quickly, an older response can arrive after a newer one.
    // Only the latest selection opens its task. Returns whether this selection opened it.
    const selectionGeneration = ++taskSelectionGeneration
    // The user may continue editing after approving a switch, while task.get is in flight.
    const snapshot = isEditorReady ? createCurrentTaskSnapshot : createCurrentFieldSnapshot
    const before = snapshot()
    const task = await sendBridgeMessage('task.get', {
      id
    })
    if (selectionGeneration !== taskSelectionGeneration) {
      return false
    }
    if (!snapshotsMatch(before, snapshot())) {
      hasUnsavedChanges()
      return false
    }

    return renderTaskEditor(task)
  }

  function saveTask() {
    return trackAppActivity(saveTaskNow)
  }

  async function saveTaskNow() {
    if (!currentTask) {
      return false
    }
    if (!canMutateCurrentTask()) {
      return false
    }

    const isNewTask = !currentTask.id
    const previousTaskListId = currentTask.taskListId
    const wasWaiting = hasActiveWaitingTarget(currentTask)
    const wasGlobalScope = activeTaskListId == null
    let switchedOperationalView = false
    clearValidationState()
    const payload = getTaskPayload()
    if (!payload.title) {
      setFieldInvalid('#task-title', true)
      setStatus('Title is required', 'error')
      $('#task-title').trigger('focus')
      return false
    }

    if (!payload.taskTypeCode) {
      setFieldInvalid('#task-type', true)
      setStatus('Task type is required', 'error')
      $('#task-type').trigger('focus')
      return false
    }

    if (!payload.taskListId) {
      setFieldInvalid('#task-list-owner', true)
      setStatus('List is required', 'error')
      $('#task-list-owner').trigger('focus')
      return false
    }

    setStatus('Saving', 'ready')
    $('#save-button').prop('disabled', true)
    const submittedFields = createCurrentFieldSnapshot()
    const submitted = buildTaskSnapshot(submittedFields, payload.body, payload.bodyFormatCode)
    let generation = taskEditorLoadGeneration

    try {
      const savedTask = await sendBridgeMessage(isNewTask ? 'task.create' : 'task.update', payload)
      if (!isCurrentTaskEditor(payload.id, generation)) return false
      if (!isNewTask) {
        if (snapshotsMatch(submitted, createCurrentTaskSnapshot())) {
          refreshCurrentTaskWithoutEditor(savedTask)
        } else {
          // Only the submitted version reached SQLite. Keep any later edits in the form.
          currentTask = savedTask
          cleanFieldSnapshot = submittedFields
          cleanTaskSnapshot = submitted
        }
        await loadTimeline(savedTask.id)
      } else {
        await renderTaskEditor(savedTask)
        generation = taskEditorLoadGeneration
      }
      if (!isCurrentTaskEditor(savedTask.id, generation)) return false

      if (isNewTask) {
        selectViewForTask(savedTask)
      } else {
        const isWaiting = Boolean((payload.activeWaitingForLabel || '').toString().trim())
        if (currentView === 'actnow'
          && (isWaiting || (!isTaskUrgent(savedTask) && !isTaskOverdue(savedTask)))) {
          currentView = isWaiting ? 'waiting' : 'active'
          switchedOperationalView = true
        } else if (savedTask.taskStatusCode === 'ACTIVE' && wasWaiting !== isWaiting) {
          if (currentView === 'ready' && isWaiting) {
            currentView = 'waiting'
            switchedOperationalView = true
          } else if (currentView === 'waiting' && !isWaiting) {
            currentView = 'ready'
            switchedOperationalView = true
          }
        }
      }

      if (!wasGlobalScope && previousTaskListId !== savedTask.taskListId) {
        changeTaskListScope(savedTask.taskListId)
        await saveLayoutPreference()
      }

      await loadTaskLists({ keepCurrentScope: true })
      if (!isCurrentTaskEditor(savedTask.id, generation)) return false
      await loadTasks({
        keepSelection: true,
        revealTaskId: switchedOperationalView ? savedTask.id : null,
        focusRevealRow: false
      })
      // A caller waiting to switch tasks must also leave newer changes open.
      if (!isCurrentTaskEditor(savedTask.id, generation) || hasUnsavedChanges()) return false
      window.Editor.markClean()
      setStatus('Saved', 'saved')
      return true
    } finally {
      if (generation === taskEditorLoadGeneration && currentTask) {
        $('#save-button').prop('disabled', !isTaskEditable(currentTask))
      }
    }
  }

  function runLifecycleAction(type, options) {
    return trackAppActivity(function () {
      return runLifecycleActionNow(type, options)
    })
  }

  async function runLifecycleActionNow(type, options) {
    if (!currentTask || !currentTask.id) {
      return
    }

    const shouldAutoSave = (type === 'task.complete' || type === 'task.cancel' || type === 'task.reopen')
      && layoutPreference.unsavedChangesAction === unsavedChangesActionCodes.save
      && isTaskEditable(currentTask)
      && (options && typeof options.hadUnsavedChanges === 'boolean'
        ? options.hadUnsavedChanges && hasUnsavedChanges()
        : hasUnsavedChanges())
    if (shouldAutoSave) {
      const saved = await saveTaskNow()
      if (!saved) {
        return
      }
    }

    const previousWaitingLabel = describeWaiting(currentTask && currentTask.activeWaitingFor)
      || String((currentTask && currentTask.activeWaitingForLabel) || '').trim()
    const task = await sendBridgeMessage(type, {
      id: currentTask.id
    })
    if (shouldStayInViewOnFinish(type)) {
      clearTaskTransitionReveal(false)
      closeTaskActionMenu()
      exitTaskSelectionMode()
      await loadTasks({ keepSelection: true })
      const staysNavigable = getNavigableTasks().some(function (item) {
        return item.id === task.id
      })
      if (staysNavigable) {
        refreshCurrentTaskWithoutEditor(task)
        await loadTimeline(task.id)
      } else {
        currentTask = null
        await selectFirstAvailableTask()
      }
      showLifecycleUndo({
        taskId: task.id,
        actionType: type,
        previousWaitingLabel: previousWaitingLabel || null
      })
      setStatus(type === 'task.cancel' ? 'Task cancelled' : 'Task completed', 'saved')
      return
    }
    selectViewForTask(task)
    beginTaskTransitionReveal(task)
    refreshCurrentTaskWithoutEditor(task, { skipTaskListRender: true })
    await loadTimeline(task.id)
    await loadTasks({
      keepSelection: true,
      revealTaskId: task.id
    })
    scheduleTaskTransitionRevealClear()
    setStatus(isTaskEditable(task) ? 'Loaded' : 'Read only', 'ready')
  }

  async function confirmCompleteWaitClear() {
    const waitingLabel = getCurrentWaitingLabel()

    if (!currentTask || currentTask.taskStatusCode !== 'ACTIVE' || !waitingLabel) {
      return true
    }

    const choice = await showCompleteWaitDialog(waitingLabel)
    closeCompleteWaitDialog()

    if (choice === 'clear') {
      $('#waiting-text').val('')
      syncWaitingClearButton()
      return true
    }

    setStatus('Task remains active', 'ready')
    return false
  }

  function getUnsavedLifecyclePromptMessage(type) {
    if (type === 'task.cancel') {
      return 'Save your changes before cancelling this task?'
    }

    if (type === 'task.reopen') {
      return 'Save your changes before reopening this task?'
    }

    return 'Save your changes before completing this task?'
  }

  async function discardCurrentTaskChanges() {
    if (!currentTask) {
      isDirty = false
      return
    }

    await trackAppActivity(async function () {
      const releaseDirtyTracking = suppressDirtyTracking()
      try {
        clearValidationState()
        renderWaitingPanel(currentTask)
        refreshCurrentTaskWithoutEditor(currentTask, { skipTaskListRender: true })
        await initializeEditorForTask(currentTask)
        isDirty = false
        setCleanTaskSnapshot()
        if (window.Editor && typeof window.Editor.markClean === 'function') {
          window.Editor.markClean()
        }
        setStatus('Changes discarded', 'ready')
      } finally {
        releaseDirtyTracking()
      }
    })
  }

  async function resolveUnsavedChangesForLifecycleAction(type) {
    if (!currentTask
        || !currentTask.id
        || layoutPreference.unsavedChangesAction !== unsavedChangesActionCodes.ask
        || !isTaskEditable(currentTask)
        || !hasUnsavedChanges()) {
      return true
    }

    const choice = await showUnsavedChangesDialog(getUnsavedLifecyclePromptMessage(type))
    if (choice === 'cancel') {
      closeUnsavedChangesDialog()
      return false
    }

    if (choice === 'discard') {
      closeUnsavedChangesDialog()
      await discardCurrentTaskChanges()
      return true
    }

    try {
      setUnsavedChangesDialogBusy(true)
      const saved = await saveTask()
      closeUnsavedChangesDialog()
      return Boolean(saved)
    } catch (error) {
      closeUnsavedChangesDialog()
      setStatus(getErrorMessage(error, 'Could not save task'), 'error')
      return false
    }
  }

  async function runCompleteButtonAction() {
    if (currentTask && currentTask.deletedAt) {
      await restoreTasks([currentTask.id], { openRestoredTask: true })
      return
    }

    const type = currentTask && (currentTask.taskStatusCode === 'COMPLETED' || currentTask.taskStatusCode === 'CANCELLED')
      ? 'task.reopen'
      : 'task.complete'

    if (!await resolveUnsavedChangesForLifecycleAction(type)) {
      return
    }

    const hadUnsavedChanges = hasUnsavedChanges()

    if (type === 'task.complete' && !await confirmCompleteWaitClear()) {
      return
    }

    await runLifecycleAction(type, { hadUnsavedChanges })
  }

  async function runCancelButtonAction() {
    if (!await resolveUnsavedChangesForLifecycleAction('task.cancel')) {
      return
    }

    const hadUnsavedChanges = hasUnsavedChanges()
    await runLifecycleAction('task.cancel', { hadUnsavedChanges })
  }

  function scrollToHelpAnchor(article, anchor) {
    if (!article || !anchor) {
      return false
    }

    let decodedAnchor = anchor
    try {
      decodedAnchor = decodeURIComponent(anchor)
    } catch (_) {
      // Keep raw anchor if it is not percent-encoded.
    }

    const target = Array.from(article.querySelectorAll('[id]')).find(function (element) {
      return element.id === decodedAnchor || element.id === anchor
    })
    if (!target) {
      return false
    }

    target.scrollIntoView({ block: 'start' })
    if (typeof target.focus === 'function') {
      target.focus({ preventScroll: true })
    }
    return true
  }

  function createHelpArticle(html) {
    const article = document.createElement('article')
    article.className = 'help-document'
    article.innerHTML = html
    const headingIds = new Map()
    article.querySelectorAll('h1, h2, h3, h4').forEach(function (heading) {
      const base = heading.textContent.trim().toLowerCase().replace(/[^\p{L}\p{N}\s-]/gu, '').replace(/\s+/g, '-')
      const count = headingIds.get(base) || 0
      headingIds.set(base, count + 1)
      heading.id = count ? `${base}-${count}` : base
      heading.tabIndex = -1
    })
    return article
  }

  function renderHelpDocument(topic, html, targetAnchor) {
    if (topic !== activeHelpTopic) {
      return
    }

    const article = createHelpArticle(html)
    article.querySelectorAll('a[href]').forEach(function (link) {
      const href = link.getAttribute('href') || ''
      const linkedTopic = href.includes('using-okf-todo.md')
        ? 'using-okf-todo'
        : href.includes('mcp-server.md')
          ? 'mcp-server'
          : href.includes('okf-layer.md')
            ? 'okf-layer'
            : null

      if (linkedTopic) {
        const hashIndex = href.indexOf('#')
        const anchor = hashIndex >= 0 ? href.slice(hashIndex + 1) : ''
        link.setAttribute('href', anchor ? `#help-${linkedTopic}-${anchor}` : `#help-${linkedTopic}`)
        link.setAttribute('data-help-topic-link', linkedTopic)
        if (anchor) {
          link.setAttribute('data-help-topic-anchor', anchor)
        }
        return
      }

      if (/^https?:\/\//i.test(href)) {
        link.setAttribute('data-external-link', href)
        link.setAttribute('target', '_blank')
        link.setAttribute('rel', 'noopener noreferrer')
        return
      }

      if (!/^[a-z][a-z\d+.-]*:/i.test(href) && !href.startsWith('#')) {
        const reference = document.createElement('span')
        reference.className = 'help-reference-text'
        reference.textContent = link.textContent
        reference.title = 'Open this reference from the repository or installed OKF bundle.'
        link.replaceWith(reference)
      }
    })

    const copyBlockOptions = topic === 'okf-layer'
      ? {
          matches: function (text) { return text.includes('Use the OKF Todo context starting at:') },
          label: 'Ready-to-use prompt',
          button: 'Copy prompt',
          success: 'OKF prompt copied',
          failure: 'Could not copy the OKF prompt'
        }
      : topic === 'mcp-server'
        ? {
            matches: function (text) { return text.includes('"mcpServers"') && text.includes('"okf-todo"') },
            label: 'Ready-to-copy configuration',
            button: 'Copy configuration',
            success: 'MCP configuration copied',
            failure: 'Could not copy the MCP configuration'
          }
        : null

    if (copyBlockOptions) {
      Array.from(article.querySelectorAll('pre code'))
        .filter(function (code) {
          return copyBlockOptions.matches(code.textContent)
        })
        .slice(0, 1)
        .forEach(function (code) {
          const pre = code.parentElement
          const copyBlock = document.createElement('div')
          copyBlock.className = 'help-copy-block'

          const toolbar = document.createElement('div')
          toolbar.className = 'help-copy-toolbar'

          const label = document.createElement('strong')
          label.textContent = copyBlockOptions.label

          const copyButton = document.createElement('button')
          copyButton.type = 'button'
          copyButton.className = 'secondary-button help-copy-button'
          copyButton.textContent = copyBlockOptions.button
          copyButton.copyText = code.textContent.trimEnd()
          copyButton.copySuccessMessage = copyBlockOptions.success
          copyButton.copyFailureMessage = copyBlockOptions.failure

          toolbar.append(label, copyButton)
          pre.replaceWith(copyBlock)
          copyBlock.append(toolbar, pre)
        })
    }

    const $helpContent = $('#help-content').empty().append(article)
    if (!targetAnchor || !scrollToHelpAnchor(article, targetAnchor)) {
      $helpContent.scrollTop(0)
    }
  }

  async function getHelpHtml(topic, forceReload = false) {
    if (!forceReload && helpDocumentCache.has(topic)) return helpDocumentCache.get(topic)

    const response = await window.fetch(`${helpTopics[topic]}?v=${Date.now()}`, { cache: 'no-store' })
    if (!response.ok) throw new Error(`Help request failed with status ${response.status}.`)
    const markdown = await prepareHelpMarkdown(topic, await response.text())
    const html = await window.Editor.renderMarkdown(markdown)
    helpDocumentCache.set(topic, html)
    return html
  }

  async function loadHelpTopic(topic, forceReload, targetAnchor) {
    if (!Object.prototype.hasOwnProperty.call(helpTopics, topic)) {
      return
    }

    activeHelpTopic = topic
    $('.help-topic-button')
      .removeClass('is-active')
      .removeAttr('aria-current')
      .filter(`[data-help-topic="${topic}"]`)
      .addClass('is-active')
      .attr('aria-current', 'page')

    $('#help-content').html('<p class="help-loading">Loading help...</p>')

    try {
      const html = await getHelpHtml(topic, forceReload)
      renderHelpDocument(topic, html, targetAnchor)
    } catch (error) {
      if (topic !== activeHelpTopic) {
        return
      }

      $('#help-content').html(`
        <div class="help-load-error" role="alert">
          <h1>Help could not be loaded</h1>
          <p>${encodeText(getErrorMessage(error, 'The local help document is unavailable.'))}</p>
          <button class="secondary-button help-retry-button" type="button" data-help-retry="${encodeAttribute(topic)}">Retry</button>
        </div>
      `)
    }
  }

  function filterShortcuts() {
    const groups = document.getElementById('shortcuts-groups')
    if (!groups.children.length) return
    const normalize = text => text.toLowerCase().replace(/\s*\+\s*/g, '+')
    const query = normalize($('#shortcuts-query').val().trim())
    for (const group of groups.children) {
      const matchesGroup = normalize(group.querySelector('h3').textContent).includes(query)
      for (const row of group.querySelectorAll('tbody tr')) {
        row.hidden = !matchesGroup && !normalize(row.dataset.search).includes(query)
      }
      group.hidden = !group.querySelector('tbody tr:not([hidden])')
    }
    $('#shortcuts-status').text('No matching shortcuts').prop('hidden', !!groups.querySelector('section:not([hidden])'))
    $('#shortcuts-body').scrollTop(0)
  }

  async function openShortcuts() {
    if (isApplicationModalOpen()) return
    setTaskFilterPopoverOpen(false, false)
    setTaskViewOverflowMenuOpen(false, false)
    $('#shortcuts-query').val('')
    $('#shortcuts-overlay').prop('hidden', false)
    const groups = document.getElementById('shortcuts-groups')
    if (groups.children.length) return filterShortcuts()

    $('#shortcuts-status').text('Loading shortcuts…').prop('hidden', false)
    try {
      // The offline guide owns the shortcut labels, groups and key combinations.
      const article = createHelpArticle(await getHelpHtml('using-okf-todo'))
      const headings = $(article).find('#hotkey-map').nextUntil('h2', 'h3')
      const keyNames = { '↑': 'up', '↓': 'down', '←': 'left', '→': 'right', Esc: 'escape', Ctrl: 'control' }
      const sections = headings.toArray().map(heading => {
        const table = heading.nextElementSibling
        const section = document.createElement('section')
        heading.removeAttribute('id')
        heading.removeAttribute('tabindex')
        table.querySelector('thead').classList.add('sr-only')
        table.querySelectorAll('tbody tr').forEach(row => {
          const names = Array.from(row.querySelectorAll('strong'), key => keyNames[key.textContent] || '')
          row.dataset.search = row.textContent + ' ' + names.join(' ')
        })
        table.querySelectorAll('strong').forEach(key => {
          const cap = document.createElement('kbd')
          cap.textContent = key.textContent
          key.replaceWith(cap)
        })
        section.append(heading, table)
        return section
      })
      if (!sections.length) throw new Error('Missing shortcut tables.')
      groups.replaceChildren(...sections)
      filterShortcuts()
    } catch {
      helpDocumentCache.delete('using-okf-todo')
      $('#shortcuts-status').text('Could not load the keyboard shortcuts. Close and reopen to try again.').prop('hidden', false)
    }
  }

  function closeShortcuts() {
    $('#shortcuts-overlay').prop('hidden', true)
  }

  function openHelp() {
    $('#help-overlay').prop('hidden', false)
    $('#help-close-button').trigger('focus')
    loadHelpTopic(activeHelpTopic, true)
  }

  function closeHelp() {
    $('#help-overlay').prop('hidden', true)
    $('#help-button').trigger('focus')
  }

  function syncPreferenceChoiceGroup(selectId) {
    const $select = $(`#${selectId}`)
    const selectedValue = String($select.val() || '')
    const isDisabled = $select.prop('disabled')
    const $group = $(`[data-preference-select="${selectId}"]`)

    $group.find('.preference-choice').each(function () {
      const isSelected = String($(this).attr('data-value')) === selectedValue
      $(this)
        .toggleClass('is-selected', isSelected)
        .attr('aria-pressed', String(isSelected))
        .prop('disabled', isDisabled)
    })
  }

  function syncPreferenceControls() {
    syncPreferenceChoiceGroup('editor-mode')
    syncPreferenceChoiceGroup('unsaved-changes-action')
    syncPreferenceChoiceGroup('finished-task-navigation')
    syncPreferenceChoiceGroup('color-scheme')
    syncPreferenceChoiceGroup('font-size')
    syncPreferenceChoiceGroup('layout-mode')
    syncPreferenceChoiceGroup('task-filter-layout')
    syncPreferenceChoiceGroup('auto-backup-retention')
    const upcomingDeadlineInput = document.getElementById('upcoming-deadline-days')
    if (upcomingDeadlineInput && document.activeElement !== upcomingDeadlineInput) {
      upcomingDeadlineInput.value = String(normalizeUpcomingDeadlineDays(layoutPreference.upcomingDeadlineDays))
    }
  }

  function setActivePreferenceSection(section) {
    if (!Object.prototype.hasOwnProperty.call(preferenceSectionLabels, section)) {
      return
    }

    activePreferenceSection = section
    $('.preferences-nav-button').each(function () {
      const isActive = $(this).attr('data-preference-section') === section
      $(this)
        .toggleClass('is-active', isActive)
        .attr('aria-current', isActive ? 'page' : null)
    })
    $('#preferences-panel-title').text(preferenceSectionLabels[section])
    $('[data-preference-panel]').each(function () {
      $(this).prop('hidden', $(this).attr('data-preference-panel') !== section)
    })
    $('.preferences-content').scrollTop(0)
  }

  function choosePreferenceValue(button) {
    const $button = $(button)
    const selectId = $button.closest('[data-preference-select]').attr('data-preference-select')
    const $select = $(`#${selectId}`)

    if (!selectId || $select.prop('disabled')) {
      return
    }

    $select.val($button.attr('data-value')).trigger('change')
    syncPreferenceChoiceGroup(selectId)
  }

  function openSettings() {
    $('#settings-overlay').prop('hidden', false)
    setActivePreferenceSection(activePreferenceSection)
    syncPreferenceControls()
    $('#settings-close-button').trigger('focus')
    loadLookupSettings().catch(function (error) {
      setStatus(getErrorMessage(error, 'Could not load lookup settings'), 'error')
      $('#lookup-settings-groups').html('<div class="empty-lookup-settings">Could not load lookup values.</div>')
    })
    loadTagSettings().catch(function (error) {
      setStatus(getErrorMessage(error, 'Could not load tags'), 'error')
      $('#tag-settings-count').text('!')
    })
    loadDatabaseStatus().catch(function (error) {
      $('#sample-data-status').text(getErrorMessage(error, 'Could not load sample data status'))
    })
    loadAutomaticBackupStatus().catch(function (error) {
      $('#auto-backup-status').addClass('is-warning').text(getErrorMessage(error, 'Could not load automatic backup status'))
    })
  }

  function closeSettings() {
    $('#settings-overlay').prop('hidden', true)
    $('#settings-button').trigger('focus')
  }

  async function openNewTaskDialog() {
    if (!taskLists.length) {
      await loadTaskLists({ keepCurrentScope: false })
    }

    renderTaskListOptions()
    $('#new-task-title-input').val('').removeClass('is-invalid')
    const needsListChoice = isGlobalTaskListScope()
    $('#new-task-list-field').prop('hidden', !needsListChoice)
    const resolvedListId = activeTaskListId || (taskLists.find(function (taskList) {
      return taskList.name.toLocaleLowerCase() === 'default list'
    }) || taskLists[0]).id
    $('#new-task-list-select').val(String(resolvedListId))
    $('#new-task-error').prop('hidden', true)
    $('#new-task-save-button, #new-task-cancel-button').prop('disabled', false)
    $('#new-task-overlay').prop('hidden', false)
    const input = $('#new-task-title-input')[0]
    input.focus()
    input.select()
  }

  function closeNewTaskDialog(restoreFirstRunModal = true) {
    $('#new-task-overlay').prop('hidden', true)
    if (restoreFirstRunModal
      && !hasSkippedFirstRunPrompt
      && (Number(databaseStatus.totalTaskCount) || 0) === 0) {
      setFirstRunModalOpen(true)
      return
    }
    $('#new-task-button').trigger('focus')
  }

  async function createTaskFromDialog() {
    if ($('#new-task-save-button').prop('disabled')) {
      return
    }

    const title = $('#new-task-title-input').val().toString().trim()
    if (!title) {
      $('#new-task-title-input').addClass('is-invalid').trigger('focus')
      $('#new-task-error').prop('hidden', false)
      return
    }

    const payload = createNewTaskPayload(title)
    if (!payload.taskListId) {
      $('#new-task-list-select').trigger('focus')
      setStatus('List is required', 'error')
      return
    }
    if (!payload.taskTypeCode) {
      setStatus('Task type lookup is missing', 'error')
      return
    }

    $('#new-task-save-button, #new-task-cancel-button').prop('disabled', true)
    $('#new-task-save-button').text('Creating')
    setStatus('Saving', 'ready')

    try {
      const createdTask = await sendBridgeMessage('task.create', payload)
      const taskId = requireSavedTaskId(createdTask)
      const savedTask = await sendBridgeMessage('task.get', { id: taskId })
      requireSavedTaskId(savedTask)
      await renderTaskEditor(savedTask)
      closeNewTaskDialog(false)
      window.Editor.focus()
      selectViewForTask(savedTask)
      await loadTaskLists({ keepCurrentScope: true })
      await loadTasks({
        keepSelection: true,
        revealTaskId: taskId,
        focusRevealRow: false
      })
      window.Editor.focus()
      isDirty = false
      window.Editor.markClean()
      setStatus('Saved', 'saved')
    } catch (error) {
      $('#new-task-save-button, #new-task-cancel-button').prop('disabled', false)
      throw error
    } finally {
      $('#new-task-save-button').text('Create task')
    }
  }

  function isApplicationModalOpen() {
    return $('.modal-overlay').filter(function () {
      return !$(this).prop('hidden')
    }).length > 0
  }

  function bindModalFocusManagement() {
    const stack = []
    let lastFocusedElement = document.activeElement
    const focusable = 'button, a[href], input, select, textarea, [tabindex], [contenteditable="true"]'
    const cancelButtons = {
      'shortcuts-overlay': '#shortcuts-close',
      'list-picker-overlay': '#list-picker-cancel',
      'confirmation-overlay': '#confirmation-cancel-button',
      'lookup-edit-overlay': '#lookup-edit-cancel-button',
      'tag-edit-overlay': '#tag-edit-cancel-button',
      'tag-list-overlay': '#tag-list-close-button',
      'lookup-list-overlay': '#lookup-list-close-button',
      'help-overlay': '#help-close-button',
      'task-export-overlay': '#task-export-cancel-button',
      'unsaved-changes-overlay': '#unsaved-cancel-button',
      'complete-wait-overlay': '#complete-wait-cancel-button',
      'settings-overlay': '#settings-close-button',
      'new-task-overlay': '#new-task-cancel-button',
      'task-list-delete-overlay': '#task-list-delete-cancel',
      'task-list-move-overlay': '#task-list-move-cancel',
      'task-lists-overlay': '#task-lists-close-button',
      'database-reset-overlay': '#database-reset-cancel-button'
    }
    function controls(overlay) {
      return $(overlay).find(focusable).filter(function () {
        return $(this).is(':visible') && !this.disabled && this.tabIndex >= 0 && !this.closest('[inert]')
      }).toArray()
    }
    function focusDialog(overlay) {
      const target = controls(overlay)[0] || overlay.querySelector('[role="dialog"]')
      if (target) {
        if (!target.matches(focusable)) target.tabIndex = -1
        target.focus({ preventScroll: true })
      }
    }
    function sync() {
      const previousTop = stack[stack.length - 1]
      for (let i = stack.length - 1; i >= 0; i--) {
        if (stack[i].overlay.hidden) stack.splice(i, 1)
      }
      document.querySelectorAll('.modal-overlay:not([hidden])').forEach(function (overlay) {
        if (!stack.some(item => item.overlay === overlay)) {
          stack.push({ overlay, returnFocus: document.activeElement })
        }
      })
      const top = stack[stack.length - 1]
      $('.app-shell').children().each(function () {
        this.inert = !!top && this !== top.overlay
      })
      stack.forEach(function (item, index) { item.overlay.style.zIndex = String(200 + index) })
      document.body.classList.toggle('has-blocking-modal', !!top)
      if (previousTop && previousTop !== top && previousTop.overlay.hidden) {
        const target = previousTop.returnFocus
        if (target?.isConnected && !target.closest('[hidden], [inert]') && !target.disabled) {
          target.focus({ preventScroll: true })
        }
      }
      if (top && !top.overlay.contains(document.activeElement)) focusDialog(top.overlay)
      return top?.overlay
    }
    const observer = new MutationObserver(sync)
    document.querySelectorAll('.modal-overlay').forEach(function (overlay) {
      observer.observe(overlay, { attributes: true, attributeFilter: ['hidden'] })
    })
    document.addEventListener('focusin', function (event) {
      const openedOverlay = event.target.closest('.modal-overlay:not([hidden])')
      if (openedOverlay && !stack.some(item => item.overlay === openedOverlay)) {
        // Some dialogs focus a control synchronously, before the visibility observer runs.
        stack.push({ overlay: openedOverlay, returnFocus: event.relatedTarget || lastFocusedElement })
      }
      lastFocusedElement = event.target
      const top = stack[stack.length - 1]?.overlay
      if (top && !top.hidden && !top.contains(event.target)) focusDialog(top)
    })
    document.addEventListener('keydown', function (event) {
      if (event.key !== 'Tab' && event.key !== 'Escape') return
      const top = sync()
      if (!top) return
      if (event.key === 'Escape') {
        event.preventDefault()
        event.stopImmediatePropagation()
        const button = document.querySelector(cancelButtons[top.id] || '#first-run-skip-button')
        // A pending restore/reset cannot be dismissed; disabled actions stay disabled.
        if (cancelButtons[top.id] || top.id === 'first-run-overlay') {
          if (button && !button.disabled) button.click()
        }
        return
      }
      const elements = controls(top)
      if (!elements.length) {
        event.preventDefault()
        return focusDialog(top)
      }
      const index = elements.indexOf(document.activeElement)
      if ((event.shiftKey && index === 0) || (!event.shiftKey && index === elements.length - 1)) {
        event.preventDefault()
        elements[event.shiftKey ? elements.length - 1 : 0].focus()
      }
    }, true)
  }

  function setFirstRunModalOpen(isOpen) {
    const $overlay = $('#first-run-overlay')
    if (!$overlay.length) {
      return
    }

    const wasHidden = $overlay.prop('hidden')
    $overlay.prop('hidden', !isOpen)

    if (isOpen && wasHidden) {
      $('#first-run-new-task-button').trigger('focus')
    }
  }

  function triggerShortcutButton(selector) {
    const $button = $(selector)
    if (!$button.length || $button.prop('disabled') || $button.prop('hidden')) {
      return
    }

    $button.trigger('click')
  }

  function triggerSaveShortcut() {
    const $openModal = $('.modal-overlay').filter(function () {
      return !$(this).prop('hidden')
    }).last()
    const $scope = $openModal.length ? $openModal : $(document)
    const $button = $scope.find('[data-save-shortcut]').filter(function () {
      return $(this).is(':visible') && !$(this).prop('disabled')
    }).last()

    if ($button.length) {
      $button.trigger('click')
    }
  }

  function resolveShortcutTargetTask() {
    const focusedShell = document.activeElement && document.activeElement.closest
      ? document.activeElement.closest('.task-row-shell[data-task-id]')
      : null
    if (focusedShell) {
      const focusedId = Number(focusedShell.getAttribute('data-task-id'))
      const focusedTask = tasks.find(function (item) { return item.id === focusedId })
        || (currentTask && currentTask.id === focusedId ? currentTask : null)
      if (focusedTask) {
        return focusedTask
      }
    }

    if (currentTask && currentTask.id) {
      return tasks.find(function (item) { return item.id === currentTask.id }) || currentTask
    }

    return null
  }

  function triggerStarShortcut() {
    const targetTask = resolveShortcutTargetTask()
    if (!targetTask || !targetTask.id || targetTask.deletedAt || currentView === 'trash') {
      return
    }

    setTaskStarred(targetTask.id, !targetTask.isStarred).catch(function (error) {
      setStatus(getErrorMessage(error, 'Could not update star'), 'error')
    })
  }

  function triggerSelectTaskShortcut() {
    if (isTaskSelectionMode) {
      exitTaskSelectionMode()
      // The rows are already rendered. A delayed focus can interrupt the next shortcut.
      const row = $('#task-list .task-row.is-selected:visible').first()
      if (row.length) {
        row.trigger('focus')
      } else {
        $('#task-select-mode-button').trigger('focus')
      }
      return
    }

    const renderedIds = getRenderedTaskIds()
    if (!renderedIds.length) {
      return
    }

    const targetTask = resolveShortcutTargetTask()
    const preselectedId = targetTask && renderedIds.includes(targetTask.id)
      ? targetTask.id
      : null
    enterTaskSelectionMode(preselectedId)
    const focusCheckboxId = preselectedId || renderedIds[0]
    $(`.task-row-shell[data-task-id="${focusCheckboxId}"] .task-row-select`).trigger('focus')
  }

  function triggerTaskActionMenuShortcut() {
    if (!$('#task-action-menu').prop('hidden')) {
      closeTaskActionMenu({ restoreFocus: true })
      return
    }

    if (isTaskSelectionMode) {
      return
    }

    const targetTask = resolveShortcutTargetTask()
    if (!targetTask || !targetTask.id) {
      return
    }

    const originElement = document.activeElement
    const rowMore = document.querySelector(`.task-row-shell[data-task-id="${targetTask.id}"] .task-row-more`)
    const detailButton = document.getElementById('task-detail-context-menu-button')
    const isDetailButtonVisible = Boolean(
      detailButton
      && !detailButton.hidden
      && !detailButton.disabled
      && getComputedStyle(detailButton).display !== 'none')
    const isRowMoreVisible = Boolean(
      rowMore
      && !rowMore.hidden
      && !rowMore.disabled
      && getComputedStyle(rowMore).display !== 'none')

    let anchor = null
    if (originElement
      && originElement.closest
      && originElement.closest('.task-row-shell[data-task-id]')
      && isRowMoreVisible) {
      rowMore.scrollIntoView({ block: 'nearest' })
      anchor = rowMore
    } else if (isDetailButtonVisible && currentTask && currentTask.id === targetTask.id) {
      anchor = detailButton
    } else if (isRowMoreVisible) {
      rowMore.scrollIntoView({ block: 'nearest' })
      anchor = rowMore
    } else if (currentTask && currentTask.id === targetTask.id) {
      anchor = document.querySelector('.task-title-rail')
    }

    if (!anchor) {
      return
    }

    openTaskActionMenu(targetTask.id, anchor, {
      returnFocusToOrigin: true,
      returnFocusElement: originElement
    })
  }

  function handleApplicationShortcut(event) {
    if (!event || event.altKey || event.metaKey) {
      return false
    }

    const key = [event.ctrlKey && 'Ctrl', event.shiftKey && 'Shift', event.key].filter(Boolean).join('+')
    const supportedKeys = new Set(['F1', 'Shift+F1', 'F2', 'F3', 'F4', 'F5', 'F6', 'F7', 'F8', 'F9', 'Ctrl+Tab'])
    if (!supportedKeys.has(key)) {
      return false
    }

    event.preventDefault()
    if (typeof event.stopImmediatePropagation === 'function') {
      event.stopImmediatePropagation()
    } else if (typeof event.stopPropagation === 'function') {
      event.stopPropagation()
    }

    if (event.repeat) {
      return true
    }

    if (!$('#task-action-menu').prop('hidden')) {
      if (key === 'F7') {
        closeTaskActionMenu({ restoreFocus: true })
        return true
      } else if (key === 'F4') {
        const $menuStar = $('#task-action-menu [data-task-action="toggle-star"]:not([hidden]):not(:disabled)')
        if ($menuStar.length) {
          $menuStar.trigger('click')
        }
        return true
      } else if (key === 'F6') {
        const $menuSelect = $('#task-action-menu [data-task-action="select"]:not([hidden]):not(:disabled)')
        if ($menuSelect.length) {
          $menuSelect.trigger('click')
        }
        return true
      } else if (key === 'F8') {
        const $menuSave = $('#task-action-menu [data-task-action="save"]:not([hidden]):not(:disabled)')
        if ($menuSave.length) {
          $menuSave.trigger('click')
          return true
        }
        closeTaskActionMenu()
      } else if (key === 'F9') {
        const $menuComplete = $('#task-action-menu [data-task-action="complete"]:not([hidden]):not(:disabled)')
        if ($menuComplete.length) {
          $menuComplete.trigger('click')
          return true
        }
        return true
      } else {
        closeTaskActionMenu()
      }
    }

    if (key === 'F8') {
      triggerSaveShortcut()
      return true
    }

    if (isApplicationModalOpen()) {
      return true
    }

    switch (key) {
      case 'Shift+F1':
        openShortcuts()
        break
      case 'F1':
        triggerShortcutButton('#help-button')
        break
      case 'F2':
        triggerShortcutButton('#new-task-button')
        break
      case 'F3':
        focusTaskSearch()
        break
      case 'F4':
        triggerStarShortcut()
        break
      case 'F5':
        openListPicker()
        break
      case 'Ctrl+Tab':
        if (previousTaskListScope && previousTaskListScope !== currentTaskListScope()) {
          activateTaskListScope(previousTaskListScope)
        } else {
          openListPicker()
        }
        break
      case 'F6':
        triggerSelectTaskShortcut()
        break
      case 'F7':
        triggerTaskActionMenuShortcut()
        break
      case 'F9':
        triggerShortcutButton('#complete-button')
        break
    }

    return true
  }

  function bindEvents() {
    $('#task-hidden-context-toggle').on('click', function () {
      revealedTaskDetails = !revealedTaskDetails
      applyTaskSectionVisibility()
    })
    $('#timeline-filter').on('change', function () { renderTimeline(currentTimelineItems) })
    $('#jump-to-comment').on('click', function () { $('#comment-text').trigger('focus') })
    $('#help-content').on('click', 'a[href^="#"]:not([data-help-topic-link])', function (event) {
      const id = decodeURIComponent(this.getAttribute('href').slice(1))
      const heading = document.getElementById(id)
      if (heading && this.closest('.help-document').contains(heading)) {
        event.preventDefault()
        heading.scrollIntoView({ block: 'start' })
        heading.focus({ preventScroll: true })
      }
    })
    $('#task-export-customize').on('click', function () {
      const show = $('#task-export-composer').prop('hidden')
      $('#task-export-composer').prop('hidden', !show)
      $(this).attr('aria-expanded', String(show)).text(show ? 'Hide customization' : 'Customize')
    })
    $('#task-export-preset').on('change', async function () {
      const preset = taskExportPresets[this.value]
      const saved = $(this).data('saved-recipe')
      taskExportSelectedColumns = preset ? preset.slice() : saved.columns.slice()
      taskExportSortMode = preset ? taskExportSortModes.currentTaskOrder : saved.sortMode
      taskExportSortDirections = preset ? {} : { ...saved.sortDirections }
      updateTaskExportColumnSelection()
      if (taskExportSelectedColumns.includes('CHECKLIST_ITEMS')) {
        try {
          await ensureTaskExportChecklistPreview()
          renderTaskExportLivePreview()
        } catch (error) {
          $('#task-export-error').text(getErrorMessage(error, 'Could not load checklist preview')).prop('hidden', false)
        }
      }
    })
    $('#task-list-switcher').on('change', function () {
      activateTaskListScope(this.value)
    })
    $('#list-picker-button').on('click', openListPicker)
    $('#list-picker-cancel').on('click', closeListPicker)
    $('#list-picker-overlay').on('click', function (event) {
      if (event.target === this) closeListPicker()
    })
    $('#list-picker-query').on('input', renderListPicker).on('keydown', handleListPickerKey)
    $('#list-picker-options').on('click', '[role="option"]', function () {
      chooseListOption(this)
    })
    $(window).on('resize', positionListPicker)
    $('#manage-task-lists-button').on('click', function () {
      allowContextSwitch().then(function (isAllowed) {
        if (!isAllowed) {
          return
        }

        $('#task-list-manager-error').prop('hidden', true)
        const preferredList = getTaskListById(activeTaskListId)
          || taskLists.find(function (taskList) {
            return taskList.name.toLocaleLowerCase() === 'default list'
          })
          || taskLists[0]
        selectedTaskListManagerId = preferredList ? preferredList.id : null
        isTaskListManagerCreating = false
        renderTaskListManager()
        $('#task-lists-overlay').prop('hidden', false)
        $(`.task-list-manager-row[data-task-list-id="${selectedTaskListManagerId}"] .task-list-manager-select`).trigger('focus')
      }).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not open task lists'), 'error')
      })
    })
    $('#task-lists-close-button').on('click', function () {
      $('#task-lists-overlay').prop('hidden', true)
      $('#manage-task-lists-button').trigger('focus')
    })
    $('#task-lists-overlay').on('click', function (event) {
      if (event.target === this) {
        $('#task-lists-close-button').trigger('click')
      }
    })
    $('#task-list-new-button').on('click', startTaskListCreation)
    $('#task-list-detail-cancel').on('click', cancelTaskListCreation)
    $('#task-list-detail-form').on('submit', function (event) {
      event.preventDefault()
      saveTaskListManagerDetails().catch(function (error) {
        $('#task-list-manager-error').text(getErrorMessage(error, 'Could not save list')).prop('hidden', false)
      })
    })
    $('#task-list-detail-name').on('input', syncTaskListDetailSaveState)
    $('#task-lists-manager').on('click', '.task-list-manager-select', function () {
      selectTaskListManagerList(Number($(this).closest('.task-list-manager-row').attr('data-task-list-id')), false)
    })
    $('#task-list-delete-button').on('click', function () {
      openTaskListDeleteDialog(selectedTaskListManagerId)
    })
    $('#task-lists-manager').on('dragstart', '.task-list-manager-row', function (event) {
      event.originalEvent.dataTransfer.setData('text/plain', $(this).attr('data-task-list-id'))
      $(this).addClass('is-dragging')
    })
    $('#task-lists-manager').on('dragend', '.task-list-manager-row', function () {
      $(this).removeClass('is-dragging')
    })
    $('#task-lists-manager').on('dragover', '.task-list-manager-row', function (event) {
      event.preventDefault()
      event.originalEvent.dataTransfer.dropEffect = 'move'
    })
    $('#task-lists-manager').on('drop', '.task-list-manager-row', function (event) {
      event.preventDefault()
      const draggedId = Number(event.originalEvent.dataTransfer.getData('text/plain'))
      const targetId = Number($(this).attr('data-task-list-id'))
      if (!draggedId || draggedId === targetId) return
      const dragged = $(`.task-list-manager-row[data-task-list-id="${draggedId}"]`)
      const target = $(this)
      const targetRect = target[0].getBoundingClientRect()
      if (event.originalEvent.clientY < targetRect.top + (targetRect.height / 2)) {
        dragged.insertBefore(target)
      } else {
        dragged.insertAfter(target)
      }
      saveTaskListOrder().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not reorder lists'), 'error')
        renderTaskListManager()
      })
    })
    $('#task-list-delete-cancel').on('click', closeTaskListDeleteDialog)
    $('#task-list-delete-confirm').on('click', function () {
      confirmTaskListDelete()
    })
    $('#task-list-move-cancel').on('click', closeTaskListMoveDialog)
    $('#task-list-move-confirm').on('click', function () {
      moveSelectedTasksToList().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not move selected tasks'), 'error')
      })
    })
    $('#task-export-button').on('click', function () {
      openTaskExportDialog().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not prepare the task export'), 'error')
      })
    })
    $('#task-export-close-button, #task-export-cancel-button').on('click', closeTaskExportDialog)
    $('#task-export-overlay').on('click', function (event) {
      if (event.target === this) {
        closeTaskExportDialog()
      }
    })
    $('#task-export-field-search').on('input', renderTaskExportFieldLibrary)
    $('#task-export-field-library-list').on('click', '.task-export-add-field', function () {
      const code = $(this).attr('data-column-code')
      if (!code || taskExportSelectedColumns.includes(code)) return
      taskExportSelectedColumns.push(code)
      updateTaskExportColumnSelection()
      if (code === 'CHECKLIST_ITEMS') {
        ensureTaskExportChecklistPreview()
          .then(renderTaskExportLivePreview)
          .catch(function (error) {
            $('#task-export-error')
              .text(getErrorMessage(error, 'Could not load checklist items for the preview'))
              .prop('hidden', false)
          })
      }
    })

    $('#task-export-preview-table').on('click', '.task-export-checklist-toggle', function () {
      const taskId = Number($(this).attr('data-task-id'))
      if (!Number.isInteger(taskId)) return
      if (taskExportExpandedChecklistTaskIds.has(taskId)) {
        taskExportExpandedChecklistTaskIds.delete(taskId)
      } else {
        taskExportExpandedChecklistTaskIds.add(taskId)
      }
      renderTaskExportLivePreview()
    })

    $('#task-export-recipe-list').on('click', '.task-export-remove-field', function () {
      const code = $(this).attr('data-column-code')
      taskExportSelectedColumns = taskExportSelectedColumns.filter(function (value) { return value !== code })
      updateTaskExportColumnSelection()
      $('#task-export-field-search').trigger('focus')
    })

    $('#task-export-recipe-list').on('click', '[data-task-export-move]', function () {
      const code = $(this).attr('data-column-code')
      const currentIndex = taskExportSelectedColumns.indexOf(code)
      const delta = $(this).attr('data-task-export-move') === 'up' ? -1 : 1
      moveTaskExportColumn(code, currentIndex + delta)
      $(`[data-task-export-move="${delta < 0 ? 'up' : 'down'}"][data-column-code="${code}"]`).trigger('focus')
    })

    $('#task-export-recipe-list').on('change', '.task-export-direction', function () {
      const code = $(this).attr('data-column-code')
      taskExportSortDirections[code] = $(this).val() === 'DESC' ? 'DESC' : 'ASC'
      updateTaskExportColumnSelection()
    })

    $('[data-task-export-sort-mode]').on('click', function () {
      taskExportSortMode = $(this).attr('data-task-export-sort-mode') === taskExportSortModes.recipe
        ? taskExportSortModes.recipe
        : taskExportSortModes.currentTaskOrder
      updateTaskExportColumnSelection()
    })

    $('#task-export-recipe-list').on('dragstart', '.task-export-recipe-row', function (event) {
      taskExportDraggedColumn = $(this).attr('data-column-code')
      $(this).addClass('is-dragging')
      if (event.originalEvent && event.originalEvent.dataTransfer) {
        event.originalEvent.dataTransfer.effectAllowed = 'move'
        event.originalEvent.dataTransfer.setData('text/plain', taskExportDraggedColumn)
      }
    })
    $('#task-export-recipe-list').on('dragover', '.task-export-recipe-row', function (event) {
      event.preventDefault()
      $('.task-export-recipe-row').removeClass('is-drop-target')
      if ($(this).attr('data-column-code') !== taskExportDraggedColumn) {
        $(this).addClass('is-drop-target')
      }
    })
    $('#task-export-recipe-list').on('drop', '.task-export-recipe-row', function (event) {
      event.preventDefault()
      const targetCode = $(this).attr('data-column-code')
      if (taskExportDraggedColumn && targetCode && targetCode !== taskExportDraggedColumn) {
        moveTaskExportColumn(taskExportDraggedColumn, taskExportSelectedColumns.indexOf(targetCode))
      }
      taskExportDraggedColumn = null
      $('.task-export-recipe-row').removeClass('is-dragging is-drop-target')
    })
    $('#task-export-recipe-list').on('dragend', '.task-export-recipe-row', function () {
      taskExportDraggedColumn = null
      $('.task-export-recipe-row').removeClass('is-dragging is-drop-target')
    })
    $('#task-export-confirm-button').on('click', function () {
      exportTasksToMarkdown().catch(function (error) {
        const message = getErrorMessage(error, 'Could not export tasks')
        $('#task-export-error').text(message).prop('hidden', false)
        setStatus(message, 'error')
      })
    })
    $('#task-export-copy-html-button').on('click', function () {
      copyTasksAsHtml().catch(function (error) {
        const message = getErrorMessage(error, 'Could not copy tasks as HTML')
        $('#task-export-error').text(message).prop('hidden', false)
        setStatus(message, 'error')
      })
    })

    $('#new-task-button').on('click', function () {
      allowContextSwitch().then(function (isAllowed) {
        if (isAllowed) {
          openNewTaskDialog().catch(function (error) {
            setStatus(getErrorMessage(error, 'Could not prepare a task list'), 'error')
          })
        }
      })
    })

    $('#shortcuts-button').on('click', openShortcuts)
    $('#shortcuts-close').on('click', closeShortcuts)
    $('#shortcuts-query').on('input', filterShortcuts)
    $('#shortcuts-overlay').on('click', function (event) {
      if (event.target === this) closeShortcuts()
    })
    $('#help-button').on('click', openHelp)
    $('#help-close-button').on('click', closeHelp)
    $('#help-overlay').on('click', function (event) {
      if (event.target === this) {
        closeHelp()
      }
    })
    $('.help-topic-button').on('click', function () {
      loadHelpTopic($(this).attr('data-help-topic'), false)
    })
    $('#help-content').on('click', '.help-retry-button', function () {
      loadHelpTopic($(this).attr('data-help-retry'), true)
    })
    $('#help-content').on('click', '.help-copy-button', async function () {
      const button = this
      const originalText = button.textContent
      button.disabled = true

      try {
        await copyTextToClipboard(button.copyText || '')
        button.textContent = 'Copied'
        setStatus(button.copySuccessMessage || 'Help content copied', 'saved')
      } catch (error) {
        button.textContent = 'Copy failed'
        setStatus(getErrorMessage(error, button.copyFailureMessage || 'Could not copy Help content'), 'error')
      } finally {
        window.setTimeout(function () {
          button.textContent = originalText
          button.disabled = false
        }, 1500)
      }
    })
    $('#help-content').on('click', 'a[data-help-topic-link]', function (event) {
      event.preventDefault()
      loadHelpTopic(
        $(this).attr('data-help-topic-link'),
        false,
        $(this).attr('data-help-topic-anchor') || '')
    })
    $('#help-content').on('click', 'a[data-external-link]', function (event) {
      event.preventDefault()
      sendBridgeMessage('application.externalLink.open', {
        url: $(this).attr('data-external-link')
      }).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not open the external link'), 'error')
      })
    })
    $('#help-content').on('click', 'a[href^="#"]:not([data-help-topic-link])', function (event) {
      const anchor = ($(this).attr('href') || '').slice(1)
      if (!anchor) {
        return
      }

      event.preventDefault()
      const article = document.querySelector('#help-content .help-document')
      if (article) {
        scrollToHelpAnchor(article, anchor)
      }
    })
    $('.app-brand-link').on('click', function (event) {
      event.preventDefault()
      sendBridgeMessage('application.externalLink.open', {
        url: $(this).attr('href')
      }).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not open the project link'), 'error')
      })
    })

    $('#settings-button').on('click', openSettings)
    $('#settings-close-button').on('click', closeSettings)
    $('#settings-overlay').on('click', function (event) {
      if (event.target === this) {
        closeSettings()
      }
    })
    $('.preferences-nav-button').on('click', function () {
      const section = $(this).attr('data-preference-section')
      setActivePreferenceSection(section)
      if (section === 'database') {
        loadAutomaticBackupStatus().catch(function (error) {
          $('#auto-backup-status').addClass('is-warning').text(getErrorMessage(error, 'Could not load automatic backup status'))
        })
      } else if (section === 'sample-data') {
        loadDatabaseStatus().catch(function (error) {
          $('#sample-data-status').text(getErrorMessage(error, 'Could not load sample data status'))
        })
      }
    })
    $('#settings-overlay').on('click', '.preference-choice', function () {
      choosePreferenceValue(this)
    })
    $('#settings-overlay').on('click', '.lookup-group-button[data-lookup-group]', function () {
      openLookupList($(this).attr('data-lookup-group')).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not open lookup values'), 'error')
      })
    })
    $('#tag-settings-button').on('click', function () {
      openTagList().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not load tags'), 'error')
      })
    })
    $('#tag-list-close-button, #tag-list-done-button').on('click', closeTagList)
    $('#tag-list-overlay').on('click', function (event) {
      if (event.target === this) closeTagList()
    })
    $('#tag-list-items').on('click', '.tag-list-edit-button', function () {
      openTagEdit(Number($(this).attr('data-tag-id')))
    })
    $('#tag-edit-cancel-button').on('click', closeTagEdit)
    $('#tag-edit-overlay').on('click', function (event) {
      if (event.target === this) closeTagEdit()
    })
    $('#tag-edit-value, #tag-merge-target').on('input change', function () {
      $(this).removeClass('is-invalid')
      $('#tag-edit-error').text('').prop('hidden', true)
    })
    $('#tag-edit-save-button').on('click', function () {
      saveTagEdit().catch(function (error) {
        $('#tag-edit-error').text(getErrorMessage(error, 'Could not rename tag')).prop('hidden', false)
        setStatus(getErrorMessage(error, 'Could not rename tag'), 'error')
      })
    })
    $('#tag-edit-delete-button').on('click', function () {
      deleteTagEdit().catch(function (error) {
        $('#tag-edit-error').text(getErrorMessage(error, 'Could not delete tag')).prop('hidden', false)
        setStatus(getErrorMessage(error, 'Could not delete tag'), 'error')
      })
    })
    $('#tag-edit-merge-button').on('click', function () {
      mergeTagEdit().catch(function (error) {
        $('#tag-edit-error').text(getErrorMessage(error, 'Could not merge tags')).prop('hidden', false)
        setStatus(getErrorMessage(error, 'Could not merge tags'), 'error')
      })
    })
    $('#tag-edit-value').on('keydown', function (event) {
      if (event.key === 'Enter') {
        event.preventDefault()
        saveTagEdit().catch(function (error) {
          $('#tag-edit-error').text(getErrorMessage(error, 'Could not rename tag')).prop('hidden', false)
          setStatus(getErrorMessage(error, 'Could not rename tag'), 'error')
        })
      }
    })
    $('#lookup-list-close-button, #lookup-list-done-button').on('click', closeLookupList)
    $('#lookup-list-overlay').on('click', function (event) {
      if (event.target === this) {
        closeLookupList()
      }
    })
    $('#lookup-list-new-button').on('click', function () {
      openLookupEdit(null)
    })
    $('#lookup-list-items').on('click', '.lookup-list-edit-button', function () {
      openLookupEdit($(this).attr('data-code'))
    })
    $('#lookup-list-items').on('click', '.lookup-reorder-button', function () {
      reorderLookupItem($(this).attr('data-code'), $(this).attr('data-direction')).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not save lookup order'), 'error')
      })
    })
    $('#lookup-edit-cancel-button').on('click', closeLookupEdit)
    $('#lookup-edit-overlay').on('click', function (event) {
      if (event.target === this) {
        closeLookupEdit()
      }
    })
    $('#lookup-edit-code, #lookup-edit-name').on('input', function () {
      $(this).removeClass('is-invalid')
      $('#lookup-edit-error').prop('hidden', true).text('')
      updateLookupEditPreview()
    })
    $('#lookup-reset-colors-button').on('click', resetLookupColors)
    $('#lookup-reset-all-colors-button').on('click', resetAllLookupColors)
    $('#lookup-background-swatches').on('change', 'input', function () {
      $('#lookup-edit-background-color').val(this.value)
      syncLookupTextColor()
    })
    $('#lookup-text-choices').on('change', 'input', function () {
      lookupColorState.mode = this.value === 'auto' ? 'auto' : 'color'
      if (this.value !== 'auto') lookupColorState.foreground = this.value
      syncLookupTextColor()
    })
    $('#lookup-edit-save-button').on('click', function () {
      saveLookupEdit().catch(function (error) {
        $('#lookup-edit-error').text(getErrorMessage(error, 'Could not save lookup')).prop('hidden', false)
        setStatus(getErrorMessage(error, 'Could not save lookup'), 'error')
      })
    })
    $('#lookup-edit-delete-button').on('click', function () {
      deleteLookupEdit().catch(function (error) {
        $('#lookup-edit-error').text(getErrorMessage(error, 'Could not delete lookup')).prop('hidden', false)
        setStatus(getErrorMessage(error, 'Could not delete lookup'), 'error')
      })
    })
    $('#lookup-edit-overlay').on('keydown', 'input', function (event) {
      if (event.key === 'Enter') {
        event.preventDefault()
        saveLookupEdit().catch(function (error) {
          $('#lookup-edit-error').text(getErrorMessage(error, 'Could not save lookup')).prop('hidden', false)
          setStatus(getErrorMessage(error, 'Could not save lookup'), 'error')
        })
      }
    })
    $('#unsaved-save-button').on('click', function () {
      resolveUnsavedChangesDialog('save')
    })
    $('#unsaved-discard-button').on('click', function () {
      resolveUnsavedChangesDialog('discard')
    })
    $('#unsaved-cancel-button').on('click', function () {
      resolveUnsavedChangesDialog('cancel')
    })
    $('#unsaved-changes-overlay').on('click', function (event) {
      if (event.target === this) {
        resolveUnsavedChangesDialog('cancel')
      }
    })
    $('#complete-wait-clear-button').on('click', function () {
      resolveCompleteWaitDialog('clear')
    })
    $('#complete-wait-cancel-button').on('click', function () {
      resolveCompleteWaitDialog('cancel')
    })
    $('#complete-wait-overlay').on('click', function (event) {
      if (event.target === this) {
        resolveCompleteWaitDialog('cancel')
      }
    })
    $('#confirmation-cancel-button').on('click', function () { resolveConfirmationDialog(false) })
    $('#confirmation-confirm-button').on('click', function () { resolveConfirmationDialog(true) })
    $('#confirmation-overlay').on('click', function (event) {
      if (event.target === this) resolveConfirmationDialog(false)
    })
    $('#new-task-cancel-button').on('click', function () { closeNewTaskDialog() })
    $('#new-task-save-button').on('click', function () {
      createTaskFromDialog().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not create task'), 'error')
      })
    })
    $('#new-task-title-input').on('input', function () {
      $(this).removeClass('is-invalid')
      $('#new-task-error').prop('hidden', true)
    })
    $('#new-task-title-input').on('keydown', function (event) {
      if (event.key === 'Enter') {
        event.preventDefault()
        createTaskFromDialog().catch(function (error) {
          setStatus(getErrorMessage(error, 'Could not create task'), 'error')
        })
      }
    })
    $(document).on('keydown', function (event) {
      if (event.key === 'Escape' && !$('#confirmation-overlay').prop('hidden')) {
        resolveConfirmationDialog(false)
        return
      }
      if (event.key === 'Escape' && !$('#lookup-edit-overlay').prop('hidden')) {
        closeLookupEdit()
        return
      }
      if (event.key === 'Escape' && !$('#tag-edit-overlay').prop('hidden')) {
        closeTagEdit()
        return
      }
      if (event.key === 'Escape' && !$('#tag-list-overlay').prop('hidden')) {
        closeTagList()
        return
      }
      if (event.key === 'Escape' && !$('#lookup-list-overlay').prop('hidden')) {
        closeLookupList()
        return
      }
      if (event.key === 'Escape' && !$('#help-overlay').prop('hidden')) {
        closeHelp()
        return
      }
      if (event.key === 'Escape' && !$('#task-export-overlay').prop('hidden')) {
        closeTaskExportDialog()
        return
      }
      if (event.key === 'Escape' && !$('#unsaved-changes-overlay').prop('hidden')) {
        resolveUnsavedChangesDialog('cancel')
      }
      if (event.key === 'Escape' && !$('#complete-wait-overlay').prop('hidden')) {
        resolveCompleteWaitDialog('cancel')
      }
      if (event.key === 'Escape' && !$('#settings-overlay').prop('hidden')) {
        closeSettings()
      }
      if (event.key === 'Escape' && !$('#new-task-overlay').prop('hidden')) {
        closeNewTaskDialog()
      }
    })

    $('#task-list').on('click', '.task-row', function () {
      const taskId = Number($(this).attr('data-task-id'))
      if (isTaskSelectionMode) {
        toggleTaskSelection(taskId, !selectedTaskIds.has(taskId))
        return
      }
      selectTaskWithUnsavedCheck(taskId)
    })

    $('#task-list').on('change', '.task-row-select', function () {
      toggleTaskSelection(Number($(this).attr('data-task-id')), $(this).prop('checked'))
    })
    $('#task-list').on('click', '.task-row-star-button', function () {
      const taskId = Number($(this).attr('data-task-id'))
      const task = tasks.find(function (item) { return item.id === taskId })
      if (!task) {
        return
      }
      setTaskStarred(taskId, !task.isStarred).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not update star'), 'error')
      })
    })
    $('#task-list').on('click', '.task-row-more', function () {
      const taskId = Number($(this).attr('data-task-id'))
      if (!$('#task-action-menu').prop('hidden')
        && activeTaskActionMenuId === taskId
        && activeTaskActionMenuAnchor === this) {
        closeTaskActionMenu({ restoreFocus: true })
        return
      }
      openTaskActionMenu(taskId, this)
    })
    $('#task-list').on('click', '#starred-finished-toggle', function () {
      starredFinishedExpanded = !starredFinishedExpanded
      renderTaskList()
    })

    $('#task-list').on('keydown', function (event) {
      if (event.key === 'ContextMenu' || (event.shiftKey && event.key === 'F10')) {
        if (!isTaskSelectionMode) {
          event.preventDefault()
          triggerTaskActionMenuShortcut()
        }
        return
      }

      if ($(event.target).is('input, textarea, select')) {
        return
      }

      if (['ArrowDown', 'ArrowRight', 'ArrowUp', 'ArrowLeft'].includes(event.key)) {
        event.preventDefault()
        navigateTaskRows(event.key, event.target)
        return
      }

      if (event.key === 'Home') {
        event.preventDefault()
        selectVisibleTaskByIndex(0)
        return
      }

      if (event.key === 'End') {
        event.preventDefault()
        selectVisibleTaskByIndex(Infinity)
        return
      }

      if (isTextEntryKey(event)) {
        event.preventDefault()
        focusTaskSearchWithKey(event.key)
      }
    })

    $('#task-view').on('change', function () {
      switchTaskView($(this).val().toString())
    })

    $('.task-view-rail').on('click', '.task-view-rail-button', function () {
      switchTaskView($(this).attr('data-task-view'))
    })

    $('#task-select-mode-button').on('click', function () {
      if (isTaskSelectionMode) {
        exitTaskSelectionMode()
      } else {
        enterTaskSelectionMode()
      }
    })
    $('#task-selection-coachmark-dismiss').on('click', function () {
      acknowledgeTaskSelectionCoachmark()
      $('#task-select-mode-button').trigger('focus')
    })
    $('#task-selection-cancel').on('click', exitTaskSelectionMode)
    $('#task-select-all').on('change', function () {
      const isSelected = $(this).prop('checked')
      getRenderedTaskIds().forEach(function (taskId) {
        toggleTaskSelection(taskId, isSelected)
      })
    })
    $('#task-bulk-star').on('click', function () {
      setSelectedTasksStarred(true).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not star selected tasks'), 'error')
      })
    })
    $('#task-bulk-unstar').on('click', function () {
      setSelectedTasksStarred(false).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not unstar selected tasks'), 'error')
      })
    })
    $('#task-bulk-move-list').on('click', function () {
      openTaskListMoveDialog()
    })
    $('#task-bulk-restore').on('click', function () {
      restoreTasks(Array.from(selectedTaskIds)).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not restore selected tasks'), 'error')
      })
    })
    $('#task-bulk-trash').on('click', function () {
      moveTasksToTrash(Array.from(selectedTaskIds)).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not move selected tasks to Trash'), 'error')
      })
    })
    $('#task-bulk-delete-permanently').on('click', function () {
      deleteTasksPermanently(Array.from(selectedTaskIds)).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not delete selected tasks permanently'), 'error')
      })
    })
    $('#task-view-overflow-button').on('click', function () {
      setTaskViewOverflowMenuOpen($('#task-view-overflow-menu').prop('hidden'), true)
    })
    $('#task-view-move-cancelled').on('click', function () {
      moveAllCancelledTasksToTrash().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not move cancelled tasks to Trash'), 'error')
      })
    })
    $('#trash-empty-button').on('click', function () {
      emptyTrash().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not empty Trash'), 'error')
      })
    })
    $('#task-detail-context-menu-button').on('click', function () {
      if (currentTask && currentTask.id) {
        if (!$('#task-action-menu').prop('hidden')
          && activeTaskActionMenuId === currentTask.id
          && activeTaskActionMenuAnchor === this) {
          closeTaskActionMenu({ restoreFocus: true })
          return
        }
        openTaskActionMenu(currentTask.id, this)
      }
    })
    $('#task-action-menu').on('keydown', function (event) {
      const items = getVisibleTaskActionMenuItems()
      if (!items.length) {
        return
      }
      const currentIndex = items.indexOf(document.activeElement)
      if (event.key === 'ArrowDown') {
        event.preventDefault()
        const nextIndex = currentIndex < 0 ? 0 : (currentIndex + 1) % items.length
        items[nextIndex].focus()
      } else if (event.key === 'ArrowUp') {
        event.preventDefault()
        const prevIndex = currentIndex <= 0 ? items.length - 1 : currentIndex - 1
        items[prevIndex].focus()
      } else if (event.key === 'Home') {
        event.preventDefault()
        items[0].focus()
      } else if (event.key === 'End') {
        event.preventDefault()
        items[items.length - 1].focus()
      } else if (event.key === 'Tab') {
        closeTaskActionMenu({ restoreFocus: false })
      }
    })
    $('#task-action-menu').on('click', '.task-action-menu-item', function () {
      const taskId = activeTaskActionMenuId
      const action = $(this).attr('data-task-action')
      if (!taskId) {
        return
      }
      const task = tasks.find(function (item) { return item.id === taskId })
        || (currentTask && currentTask.id === taskId ? currentTask : null)
      closeTaskActionMenu()
      let promise
      if (action === 'save') {
        promise = saveTask()
      } else if (action === 'complete') {
        promise = runTaskLifecycleFromMenu(taskId, 'task.complete')
      } else if (action === 'clear-waiting') {
        promise = clearTaskWaitingFromMenu(taskId)
      } else if (action === 'reopen') {
        promise = runTaskLifecycleFromMenu(taskId, 'task.reopen')
      } else if (action === 'cancel') {
        promise = runTaskLifecycleFromMenu(taskId, 'task.cancel')
      } else if (action === 'toggle-star') {
        if (!task || task.deletedAt) {
          return
        }
        promise = setTaskStarred(taskId, !task.isStarred)
      } else if (action === 'move-list') {
        openTaskListMoveDialog([taskId])
        return
      } else if (action === 'select') {
        enterTaskSelectionMode(taskId)
        $(`.task-row-shell[data-task-id="${taskId}"] .task-row-select`).trigger('focus')
        return
      } else if (action === 'restore') {
        promise = restoreTasks([taskId], { openRestoredTask: currentTask && currentTask.id === taskId })
      } else if (action === 'delete-permanently') {
        promise = deleteTasksPermanently([taskId])
      } else if (action === 'trash') {
        promise = moveTasksToTrash([taskId])
      } else {
        return
      }
      promise.catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not update task'), 'error')
      })
    })
    $('#task-undo-button').on('click', function () {
      if (lastLifecycleUndo) {
        undoTaskLifecycle().catch(function (error) {
          setStatus(getErrorMessage(error, 'Could not reopen task'), 'error')
        })
        return
      }
      if (lastTaskListMove) {
        undoTaskListMove().catch(function (error) {
          setStatus(getErrorMessage(error, 'Could not undo list move'), 'error')
        })
        return
      }
      const taskIds = lastTrashedTaskIds.slice()
      restoreTasks(taskIds).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not restore task'), 'error')
      })
    })
    $('#task-undo-dismiss').on('click', dismissTrashUndo)

    $('#task-search').on('input', renderTaskList)
    $('#task-search').on('keydown', function (event) {
      if ((event.key !== 'Enter' && event.key !== 'ArrowDown')
          || event.originalEvent?.isComposing || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) {
        return
      }
      event.preventDefault()
      if (!event.repeat) {
        const action = event.key === 'ArrowDown' ? () => selectVisibleTaskByIndex(0) : submitTaskSearch
        trackAppActivity(action).catch(function (error) {
          setStatus(getErrorMessage(error, 'Could not open task'), 'error')
        })
      }
    })
    $('#task-tag-filter').on('change', renderTaskList)
    $('#task-type-filter, #task-status-filter, #task-priority-filter').on('change', renderTaskList)
    $('#task-filter-button').on('click', function () {
      const isOpen = $('#task-filter-popover').prop('hidden')
      setTaskFilterPopoverOpen(isOpen, isOpen)
    })
    $(window).on('resize', positionTaskFilterPopover)
    $('#task-filter-summary').on('click', '.task-filter-chip', function () {
      const filter = $(this).attr('data-filter')
      if (filter) {
        $(`#${filter}-filter`).val('')
        renderTaskList()
        return
      }

      const tag = $(this).attr('data-tag')
      const selected = getSelectedTaskTagFilterValues().filter(function (value) {
        return value !== tag
      })
      $('#task-tag-filter').val(selected).trigger('change.select2')
      renderTaskList()
    })
    $('#task-filter-clear').on('click', clearTaskFilters)
    $(document).on('click', function (event) {
      if (isCompactTaskFilterLayout()
          && !$(event.target).closest('.task-filter-menu, #task-filter-popover').length) {
        setTaskFilterPopoverOpen(false, false)
      }
      if (!$(event.target).closest('#task-action-menu, .task-row-more, #task-detail-context-menu-button').length) {
        closeTaskActionMenu()
      }
      if (!$(event.target).closest('.task-view-header-menu').length) {
        setTaskViewOverflowMenuOpen(false, false)
      }
    })
    $(document).on('keydown', function (event) {
      if (isCompactTaskFilterLayout()
          && event.key === 'Escape'
          && !$('#task-filter-popover').prop('hidden')) {
        event.preventDefault()
        setTaskFilterPopoverOpen(false, false)
        $('#task-filter-button').trigger('focus')
        return
      }

      if (event.key === 'Escape' && !$('#task-action-menu').prop('hidden')) {
        event.preventDefault()
        closeTaskActionMenu({ restoreFocus: true })
        return
      }

      if (event.key === 'Escape' && !$('#task-view-overflow-menu').prop('hidden')) {
        event.preventDefault()
        setTaskViewOverflowMenuOpen(false, false)
        $('#task-view-overflow-button').trigger('focus')
        return
      }

      if (event.key === 'Escape' && isTaskSelectionMode) {
        event.preventDefault()
        exitTaskSelectionMode()
        return
      }

      if (event.key === 'Escape' && !event.originalEvent?.isComposing) {
        const inSearch = event.target.id === 'task-search'
        const inResults = event.target.closest('#task-list') && $('#task-search').val()
        if (inSearch || inResults) {
          event.preventDefault()
          if (!event.repeat) {
            clearSearchAndFocusQueue()
          }
        }
        return
      }

      handleApplicationShortcut(event)
    })
    $('#task-sort').on('change', function () {
      taskSortModes[currentView] = getTaskSortOption($(this).val().toString()).code
      layoutPreference.taskSortModes = taskSortModes
      syncTaskSortControl()
      renderTaskList()
      scheduleLayoutPreferenceSave()
    })
    $('#task-sort-direction').on('click', function () {
      taskSortDirections[currentView] = getCurrentTaskSortDirection() === taskSortDirectionCodes.ascending
        ? taskSortDirectionCodes.descending
        : taskSortDirectionCodes.ascending
      layoutPreference.taskSortDirections = taskSortDirections
      syncTaskSortControl()
      renderTaskList()
      scheduleLayoutPreferenceSave()
    })
    $('#relationship-add-button').on('click', function () {
      addRelationship().catch(function (error) { setStatus(getErrorMessage(error, 'Could not add relationship'), 'error') })
    })
    $('#relationships-list').on('click', '.relationship-open', function () {
      selectRelatedTaskWithUnsavedCheck(Number($(this).attr('data-task-id'))).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not open related task'), 'error')
      })
    })
    $('#relationships-list').on('click', '.relationship-delete', async function () {
      const row = $(this).closest('.relationship-row')
      const title = row.find('.relationship-open').text()
      if (!await showConfirmationDialog('Remove relationship?', `Remove the relationship to “${title}”?`, 'Remove relationship')) return
      deleteRelationship(Number(row.attr('data-relation-id')))
        .catch(function (error) { setStatus(getErrorMessage(error, 'Could not remove relationship'), 'error') })
    })
    $('#checklist-add-button').on('click', function () {
      addChecklistItem().catch(function (error) { setStatus(getErrorMessage(error, 'Could not add checklist item'), 'error') })
    })
    $('#checklist-new-text').on('keydown', function (event) {
      if (event.key === 'Enter') {
        event.preventDefault()
        addChecklistItem().catch(function (error) { setStatus(getErrorMessage(error, 'Could not add checklist item'), 'error') })
      }
    })
    $('#checklist-list').on('change', '.checklist-completed', function () {
      const row = $(this).closest('.checklist-row')
      setChecklistItemCompleted(Number(row.attr('data-checklist-item-id')), $(this).prop('checked'))
        .catch(function (error) { setStatus(getErrorMessage(error, 'Could not update checklist item'), 'error') })
    })
    $('#checklist-list').on('change', '.checklist-text', function () {
      const row = $(this).closest('.checklist-row')
      updateChecklistItem(Number(row.attr('data-checklist-item-id')), $(this).val().toString())
        .catch(function (error) { setStatus(getErrorMessage(error, 'Could not update checklist item'), 'error') })
    })
    $('#checklist-list').on('click', '.checklist-move-up, .checklist-move-down', function () {
      const row = $(this).closest('.checklist-row')
      moveChecklistItem(Number(row.attr('data-checklist-item-id')), $(this).hasClass('checklist-move-up') ? -1 : 1)
        .catch(function (error) { setStatus(getErrorMessage(error, 'Could not reorder checklist'), 'error') })
    })
    $('#checklist-list').on('click', '.checklist-delete', async function () {
      const row = $(this).closest('.checklist-row')
      const text = row.find('.checklist-text').val().toString()
      if (!await showConfirmationDialog('Delete checklist item?', `Delete “${text}”? This cannot be undone.`, 'Delete item')) return
      deleteChecklistItem(Number(row.attr('data-checklist-item-id')))
        .catch(function (error) { setStatus(getErrorMessage(error, 'Could not delete checklist item'), 'error') })
    })
    $('#attachment-add-button').on('click', function () { $('#attachment-file').trigger('click') })
    $('#attachment-file').on('change', function () {
      trackAppActivity(addAttachment).catch(function (error) { setStatus(getErrorMessage(error, 'Could not add attachment'), 'error') })
    })
    $('#attachment-list').on('click', '.attachment-download-button', function () {
      downloadAttachment(Number($(this).attr('data-attachment-id'))).catch(function (error) { setStatus(getErrorMessage(error, 'Could not download attachment'), 'error') })
    })
    $('#attachment-list').on('click', '.attachment-delete-button', async function () {
      const fileName = $(this).closest('.attachment-row').find('.attachment-name').text()
      if (!await showConfirmationDialog('Remove attachment?', `Remove “${fileName}”? This cannot be undone.`, 'Remove file')) return
      deleteAttachment(Number($(this).attr('data-attachment-id'))).catch(function (error) { setStatus(getErrorMessage(error, 'Could not remove attachment'), 'error') })
    })
    $('#task-form').on('input change', '#task-title, #task-list-owner, #task-type, #task-priority, #task-deadline, #task-tags, #task-source, #task-source-reference, #task-source-url, #task-owner, #task-responsible, #waiting-text', markDirty)
    $('#waiting-text').on('input change', syncWaitingClearButton)
    $('#waiting-clear-button').on('click', function () {
      const input = $('#waiting-text')
      if (input.prop('disabled')) return
      input.val('').trigger('input').trigger('focus')
    })
    $('#comment-add-button').on('click', function () {
      addComment().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not add comment'), 'error')
      })
    })
    $('#comment-text').on('input', function () {
      commentDraftRevision += 1
      $(this).removeClass('is-invalid')
    })
    $('#comment-text').on('keydown', function (event) {
      if ((event.ctrlKey || event.metaKey) && event.key === 'Enter') {
        event.preventDefault()
        addComment().catch(function (error) {
          setStatus(getErrorMessage(error, 'Could not add comment'), 'error')
        })
      }
    })
    $('#timeline-list').on('click', '.timeline-delete-comment-button', async function () {
      if (!await showConfirmationDialog('Delete comment?', 'Delete this comment? This cannot be undone.', 'Delete comment')) return
      deleteComment(Number($(this).attr('data-comment-id'))).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not delete comment'), 'error')
      })
    })
    $('#editor-mode').on('change', function () {
      trackAppActivity(switchEditorMode).catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not switch editor'), 'error')
      })
    })
    const editorHeightResizer = document.getElementById('editor-height-resizer')
    editorHeightResizer.addEventListener('pointerdown', beginEditorHeightResize)
    editorHeightResizer.addEventListener('pointermove', updateEditorHeightResize)
    editorHeightResizer.addEventListener('pointerup', finishEditorHeightResize)
    editorHeightResizer.addEventListener('pointercancel', cancelEditorHeightResize)
    editorHeightResizer.addEventListener('lostpointercapture', function (event) {
      if (editorHeightDragState && editorHeightDragState.pointerId === event.pointerId) {
        finishEditorHeightResize(event)
      }
    })
    $('#editor-height-resizer').on('keydown', resizeEditorFromKeyboard)
    $('#layout-mode').on('change', switchLayoutMode)
    $('#task-filter-layout').on('change', switchTaskFilterLayout)
    $('#unsaved-changes-action').on('change', switchUnsavedChangesAction)
    $('#finished-task-navigation').on('change', switchFinishedTaskNavigation)
    $('#upcoming-deadline-days')
      .on('input', previewUpcomingDeadlineDays)
      .on('change', switchUpcomingDeadlineDays)
      .on('keydown', function (event) {
        if (event.key === 'Enter') {
          event.preventDefault()
          $(this).trigger('change')
        }
      })
    $('#color-scheme').on('change', switchColorScheme)
    $('#font-size').on('change', switchFontSize)
    $('#show-source-fields, #show-owner, #show-responsible, #show-relationships, #allow-editing-completed-tasks, #allow-editing-cancelled-tasks')
      .on('change', saveTaskDetailPreference)
    $('#auto-backup-enabled').on('change', function () {
      const isEnabled = $(this).prop('checked')
      saveAutomaticBackupSettings(
        { enabled: isEnabled },
        isEnabled ? 'Automatic backups enabled' : 'Automatic backups turned off')
    })
    $('#auto-backup-retention').on('change', function () {
      saveAutomaticBackupSettings(
        { retentionCount: Number($(this).val()) || 14 },
        'Automatic backup retention saved')
    })
    $('#auto-backup-choose-folder-button').on('click', function () {
      chooseAutomaticBackupFolder()
    })
    $('#auto-backup-reset-folder-button').on('click', function () {
      saveAutomaticBackupSettings(
        { resetToDefaultDirectory: true },
        'Automatic backup folder reset to default')
    })
    $('#backup-database-button').on('click', function () {
      backupDatabase().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not back up database'), 'error')
      })
    })
    $('#restore-database-button').on('click', function () {
      restoreDatabase().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not restore database'), 'error')
      })
    })
    $('#add-sample-data-button').on('click', function () {
      addSampleData().catch(function (error) {
        $('#sample-data-status').text(getErrorMessage(error, 'Could not add sample data'))
        setStatus(getErrorMessage(error, 'Could not add sample data'), 'error')
      })
    })
    $('#remove-sample-data-button').on('click', function () {
      removeSampleData().catch(function (error) {
        $('#sample-data-status').text(getErrorMessage(error, 'Could not remove sample data'))
        setStatus(getErrorMessage(error, 'Could not remove sample data'), 'error')
      })
    })
    $('#reset-empty-database-button').on('click', function () {
      openDatabaseResetDialog('EMPTY')
    })
    $('#reset-sample-database-button').on('click', function () {
      openDatabaseResetDialog('SAMPLE')
    })
    $('#database-reset-cancel-button').on('click', closeDatabaseResetDialog)
    $('#database-reset-confirmation').on('input', function () {
      $('#database-reset-confirm-button').prop(
        'disabled',
        !isDatabaseResetConfirmationValid($(this).val()))
    })
    $('#database-reset-confirm-button').on('click', function () {
      confirmDatabaseReset().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not reset database'), 'error')
      })
    })
    $('#database-close-application-button').on('click', function () {
      $(this).prop('disabled', true).text('Closing...')
      sendBridgeMessage('application.close', {}).catch(function (error) {
        $('#database-close-application-button').prop('disabled', false).text('Close OKF Todo')
        setStatus(getErrorMessage(error, 'Could not close OKF Todo'), 'error')
      })
    })
    $('#first-run-new-task-button').on('click', function () {
      setFirstRunModalOpen(false)
      openNewTaskDialog().catch(function (error) {
        setFirstRunModalOpen(true)
        setStatus(getErrorMessage(error, 'Could not prepare a task list'), 'error')
      })
    })
    $('#first-run-sample-button').on('click', function () {
      addSampleData().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not add sample data'), 'error')
      })
    })
    $('#first-run-skip-button').on('click', function () {
      hasSkippedFirstRunPrompt = true
      setFirstRunModalOpen(false)
    })
    $('#save-button').on('click', function () {
      saveTask().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not save task'), 'error')
      })
    })
    $('#complete-button').on('click', function () {
      runCompleteButtonAction().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not update completion state'), 'error')
      })
    })
    $('#cancel-button').on('click', function () {
      runCancelButtonAction().catch(function (error) {
        setStatus(getErrorMessage(error, 'Could not cancel task'), 'error')
      })
    })
    $('#task-read-only-reopen-button').on('click', function () {
      const action = currentTask && currentTask.deletedAt
        ? restoreTasks([currentTask.id], { openRestoredTask: true })
        : runLifecycleAction('task.reopen')
      action.catch(function (error) {
        setStatus(getErrorMessage(error, currentTask && currentTask.deletedAt ? 'Could not restore task' : 'Could not reopen task'), 'error')
      })
    })
    $('#task-read-only-body-toggle').on('click', toggleReadOnlyTaskBody)
    window.Editor.onChanged(markDirty)
  }

  function showFatalError(error) {
    const message = typeof error === 'string' ? error : (error.message || 'The task workspace could not be loaded.')
    $('#app').html(`
      <main class="app-shell">
        <section class="task-editor-panel">
          <p class="empty-state">${encodeText(message)}</p>
        </section>
      </main>
    `)
  }

  $(async function () {
    renderShell()
    initializeBridgeReceiver()
    bindLayoutResizer()
    bindEvents()
    bindModalFocusManagement()
    renderEmptyEditor()

    const endStartupActivity = beginAppActivity()
    try {
      await waitForNextPaint()
      await loadLayoutPreference()
      await loadTaskLists()
      lookups = await sendBridgeMessage('task.lookups.get', {})
      renderLookups()
      await loadEditorPreference()
      await loadDatabaseStatus()
      await loadTasks({ selectFirst: true })
      scheduleEditorPreload()
    } catch (error) {
      showFatalError(error)
    } finally {
      endStartupActivity()
    }
  })
})(jQuery)
