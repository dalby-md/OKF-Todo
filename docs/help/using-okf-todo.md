# Use OKF Todo Day to Day

OKF Todo is a local task application for keeping development, support, investigation, and follow-up work in one place. You can use it entirely through the desktop interface. No AI assistant, online account, or hosted service is required.

The upper-left application header includes **GitHub** for the project's source repository and **dalby.md** for the project author's website. Both open in your default browser.

This guide follows the way you normally work: choose where the task belongs, capture it quickly, add useful detail, find it again, and move it safely through completion or cancellation.

## Getting started

You only need these steps to begin using OKF Todo:

1. If the first-run dialog is open, choose **Create first task**. Otherwise, choose a list in the **List** switcher and select **New task**.
2. Enter a clear title and select **Create task**. The task is created immediately and opens in the task details area.
3. Add any useful details, such as priority, deadline, tags, or a description, then select the main **Save** button.
4. Find work again by choosing a view such as **Active**, **Ready**, or **Waiting**, or by entering text in **Search tasks**.
5. Select **Complete** when the work is finished. The task remains available in the **Completed** view.
6. Check or change your backup folder under **Settings → Data & maintenance**. Automatic backups are on by default, and **Create backup** lets you save an extra copy anywhere at any time.

If you prefer to learn with examples, choose **Explore with sample data** in the first-run dialog. You can later remove only the sample tasks from **Settings → Sample data** without removing tasks you created yourself.

That is enough to start using OKF Todo. The rest of this page is the complete guide to shortcuts, lists, views, task details, attachments, relationships, Trash, preferences, and database maintenance.

## Find a topic

Select a link to jump to that part of this guide. Keyboard users can Tab to a link and press Enter; focus follows the section heading.

- [Getting started](#getting-started)
- [Keyboard shortcuts](#hotkey-map)
- [Create and save a task](#start-with-one-task)
- [Understand the workspace](#understand-the-workspace)
- [Organize work with lists](#organize-work-with-lists)
- [Choose a view](#use-views-to-answer-a-question)
- [Search, filter, and sort](#find-and-order-tasks)
- [Task details, tags, and body](#add-the-right-amount-of-task-detail)
- [Relationships](#relationships)
- [Checklists](#checklist)
- [Attachments](#attachments)
- [Timeline and comments](#timeline-and-comments)
- [Stars](#star-work-that-deserves-attention)
- [Select several tasks](#work-with-several-tasks-at-once)
- [Export and copy](#export-or-copy-a-work-inventory)
- [Complete, cancel, and recover from Trash](#complete-cancel-reopen-and-delete-safely)
- [Preferences and colors](#personalize-the-application)
- [Backup, restore, and sample data](#protect-and-maintain-your-data)
- [Solve common problems](#solve-common-problems)

## Hotkey map

Press **Shift+F1** or select the keyboard icon beside **Help** to open **Keyboard shortcuts**. Type an action or key, such as `list` or `F8`, to narrow the results. Press **Esc** to return to your work.

If the shortcuts fail to load, press **Esc** and then **Shift+F1** to reload them from the offline guide.

### Task actions

| Action | Keys |
| --- | --- |
| New task | **F2** |
| Star or unstar a task | **F4** |
| Toggle selection mode | **F6** |
| Open or close the task menu | **F7** |
| Save changes or create a task | **F8** |
| Complete, reopen or restore a task | **F9** |

### Task search

| Action | Keys |
| --- | --- |
| Focus search and select the text | **F3** |
| Start searching from the queue | **Type** |
| Open the first match | **↓** or **Enter** |
| Jump to a task by number | **#123** then **Enter** |
| Return to search from the first task | **↑** |
| Clear search and focus the queue | **Esc** |

### List navigation

| Action | Keys |
| --- | --- |
| Search lists | **F5** |
| Return to the previous list | **Ctrl** + **Tab** |
| Highlight a list | **↑** or **↓** |
| Open the highlighted list | **Enter** |
| Cancel the switch | **Esc** |

### Queue and menus

| Action | Keys |
| --- | --- |
| Previous or next task | **↑** or **↓** |
| First or last visible task | **Home** or **End** |
| Open a row's menu | **Shift** + **F10** or **Menu** |
| Choose a menu action | **↑** or **↓** then **Enter** |
| Close a menu or exit selection mode | **Esc** |

### Task details

| Action | Keys |
| --- | --- |
| Add a checklist item | **Enter** |
| Add a comment | **Ctrl** + **Enter** |
| Resize the queue at the divider | **←** or **→** |
| Resize the stacked queue at the divider | **↑** or **↓** |
| Adjust editor height at the resize bar | **↑** or **↓** |

### Help and dialogs

| Action | Keys |
| --- | --- |
| Keyboard shortcuts | **Shift** + **F1** |
| Open Help | **F1** |
| Next control | **Tab** |
| Previous control | **Shift** + **Tab** |
| Close a dialog | **Esc** |

The function keys work from the workspace and both body editors. When a task's menu is open, **F4**, **F6** and **F9** act on that task when the corresponding action is available. **F8** activates the visible **Save**, **Save changes** or **Create task** button. **Trash** covers every list, so switching lists and starring tasks are unavailable there.

Except for **F8 Save**, function-key shortcuts do not run while an application dialog is open. Holding a key down does not repeat an action. **Ctrl+K** remains available to the editors and is not an OKF Todo shortcut.

In an application dialog, Tab and Shift+Tab stay inside the topmost dialog. Escape cancels that dialog and returns focus to the control that opened it. A required restart after database replacement cannot be dismissed. In Timeline, **Go to comment box** moves keyboard focus directly to the comment box.

## Start with one task

Selecting **Create task** in the **New task** dialog saves the task immediately and moves focus into the body editor. The checklist, attachments, comments, relationships, **Complete**, and **Cancel task** controls become available as soon as the dialog closes; you do not need to press the main **Save** button a second time to finish creating the task.

Use the main **Save** button (or **F8**) for changes you make after creation. By default, if you try to leave or transition a task that has unsaved changes, OKF Todo opens a warning dialog asking whether to **Save**, **Discard**, or **Cancel**:

- **Save** keeps the changes and continues.
- **Discard** abandons the changes and continues.
- **Cancel** stays on the current task so you can keep editing.

If you prefer OKF Todo to save edits without asking, open **Settings → General** and set **Unsaved changes** to **Save automatically**.

If you keep editing while a save is in progress, **Unsaved changes** tells you that the newer edits still need saving. Press **F8** again to save them. Starring or unstarring a task also leaves your edits in place.

If you edit the open task while another task is loading, OKF Todo keeps the task you're editing open. Select the other task again when you're ready to switch.

## Understand the workspace

The workspace has four parts:

| Area | What it controls |
| --- | --- |
| **List switcher** | Chooses which task list you are working in, or selects **All lists**. |
| **Views** | Chooses the kind of work to show, such as Active, Ready, Waiting, Completed, or Trash. |
| **Task queue** | Searches, filters, sorts, selects, opens, and exports tasks in the current list scope. |
| **Task details** | Shows and edits the selected task. |

When no task is selected, the detail area shows a simple selection prompt. Selecting another task opens its details from the top.

The status pill beside the application actions reports saves, copied content, completed operations, and errors. Longer messages wrap or use their own header row so the complete feedback remains readable.

The list switcher and the Views rail work together. For example, selecting the **Support** list and the **Waiting** view shows waiting tasks in Support. Selecting **All lists** and **Waiting** shows waiting tasks across every list.

Two labels that sound similar have different purposes:

- **All lists** is a list scope. It combines tasks from every concrete list.
- **All** is a view. It includes active, completed, and cancelled tasks within the selected list scope.

**Trash** is always global. It shows trashed tasks from every list, regardless of the list currently shown in the header.

## Organize work with lists

Every task belongs to one list. A new installation starts with **Default list**.

Use lists for durable areas of responsibility, projects, customers, or contexts—for example **Support**, **Release 2.4**, **Internal improvements**, or **Customer A**. Use views, priorities, deadlines, and tags for characteristics that cut across those areas.

### Switch lists

Choose a list in the header or press **F5** to open **Switch lists**. Type part of a name in **Search lists** or use **↑** and **↓** to highlight a list. A check mark identifies the current list. Press **Enter** to switch and focus the task queue, or **Esc** to return without switching.

Press **Ctrl+Tab** to return to the previous list. For example, switch from **Support** to **Internal improvements** with **F5**, then press **Ctrl+Tab** each time you want to move between them. If you haven't switched lists yet, **Ctrl+Tab** opens **Switch lists**. Both shortcuts work while you edit a task and follow your **Unsaved changes** preference.

During this session, OKF Todo remembers each list's view, search, filters, selected task and scroll position. A list you haven't visited opens in **Active** with an empty search and no filters. If the previous task is no longer visible, the first visible result opens instead. After a restart, OKF Todo remembers which list you chose. **Trash** always covers every list, so leave **Trash** before switching lists.

Choose **All lists** when you need a cross-list overview. Task rows then show a subtle list-name pill, and text search can also match list names.

### Manage lists

Select **Manage** beside the list switcher to:

- add a list;
- rename a list;
- drag lists into your preferred order;
- see how many tasks each list contains; or
- delete a list safely.

At least one list must always remain. If you delete a list that contains tasks, OKF Todo requires another list as the destination and shows the complete number of affected tasks, including tasks in Trash. The tasks are moved; they are not deleted.

### Move tasks between lists

For one task, use its **List** field or the task-row menu, choose the destination, and save the change.

For several tasks:

1. Select **Select tasks** in the task-queue header.
2. Select the tasks you want to move.
3. Choose **Move selected to list**.
4. Select the destination list.

After a bulk move, the confirmation message offers **Undo**.

## Use views to answer a question

Views are shortcuts to meaningful subsets of work:

The task queue shows a description of the selected view above the results. You can also hover over a view in the navigation rail for its description. Views that contain only active work omit the repetitive Active badge; mixed views keep explicit lifecycle labels.

| View | Use it when you want to… |
| --- | --- |
| **All** | See active, completed, and cancelled work together. This is the first view in the Views rail. |
| **Active** | See all current unfinished work, including tasks that are waiting. |
| **Ready** | See active tasks that have no unresolved waiting target and can be worked on now. |
| **Starred** | Return to tasks you deliberately marked for focus. Finished starred tasks remain available in a collapsed Finished group. |
| **Attention** | See all urgent or overdue active work, including tasks waiting for someone or something. Use it to review what needs attention, even when you cannot act yet. |
| **Act now** | The same as Attention, with waiting tasks excluded. |
| **Waiting** | See tasks that depend on a person, team, case, response, or other external event. |
| **Completed** | Review completed work. |
| **Trash** | Restore tasks or permanently remove them. |

**Ready** and **Waiting** divide active work by whether it has an unresolved waiting target. Use **Ready** as the focused queue for work you can advance now, and return to **Active** when you need the complete unfinished picture.

**Attention** uses an OR rule: a task belongs there when it has Urgent priority, when its deadline is overdue, or both. Overdue means before today; a task due today is not overdue. A task that is both urgent and overdue appears only in the first group, never twice.

**Act now** is the part of Attention that is not waiting for someone or something. For example, an overdue task waiting for a customer reply appears in **Attention**, but not **Act now**. Clear its waiting target and it appears in both views. A task that is neither urgent nor overdue appears in neither view, even if it is ready to work on.

Both views group tasks as **Urgent and overdue**, **Overdue**, then **Urgent**. Hover over either view in the navigation rail or the information icon beside its heading to see the difference explained. Adding a waiting target from Act now moves the saved task to **Waiting** and keeps it selected.

When you add a waiting target while working in **Ready**, saving moves the task to **Waiting** and keeps it selected. Clearing the waiting target from **Waiting** moves it back to **Ready** in the same way.

When completing or cancelling a task, OKF Todo stays in the current view by default and shows a temporary **Undo** popup (like Trash). If the finished task leaves the current view, the next available task is selected. Click **Undo** to reopen the task (and restore any waiting target that was cleared). To switch automatically to **Completed** or **All** and keep the finished task selected instead, open **Settings → General → Finishing tasks** (**After completing or cancelling**) and choose **Switch to view**. Reopening or restoring a task still opens the view where it belongs, and only the task queue scrolls to reveal it; the surrounding workspace stays in place.

## Find and order tasks

Completed and cancelled tasks have muted, struck-through titles in the task queue, including when they appear alongside open work in **All**, **Starred**, or **Trash**. Their status badges distinguish **✓ Completed** from **✕ Cancelled** (using your configured status names). Dates, other metadata, and actions remain readable. Closed tasks do not show overdue warnings or attention colors for priority and waiting. Select a task to review it, or use **Reopen** to return it to active work; restore a trashed task first.

### Search

Use **Search tasks** to match:

- title;
- task type;
- lifecycle status;
- priority;
- waiting target;
- owner;
- responsible person; and
- tags.

When **All lists** is selected, search also matches list names.

Start typing while the task queue has focus, or press **F3** to select the search text from anywhere in the workspace, including either body editor. If you press **F3** while a task is opening, the search box keeps keyboard focus. Press **↓** or **Enter** to open the first visible match. If there are no matches, you can keep typing.

Use **↓** and **↑** to browse the results. Press **↑** on the first task to return to **Search tasks**. The search text is selected so you can type a new query or press **↓** to return to the same results.

Press **Esc** in the search box or the results to clear the search. The queue scrolls to the selected task so you can keep using the arrow keys. Other filters stay in place. If they hide the selected task, the queue itself gets focus.

To open a task by number, press **F3**, type `#123` and press **Enter**. OKF Todo looks for that exact task across all lists and views, including **Trash**. When it finds the task, it clears the search, switches lists or views as needed and clears field filters only if they hide the task. **All lists** stays selected if you were already using it. Entering `123` without the `#` searches for text.

### Filter

The default **Compact** layout places these controls in **Filters** beside search:

- **Tags** selects one or more existing tags.
- **Type** selects one task type.
- **Status** selects one lifecycle status, such as Active, Completed, or Cancelled.
- **Priority** selects one priority.

Select **Filters** to open the panel. Its number shows how many tag, type, status, and priority filters are selected.

To keep all four controls visible, open **Settings → Appearance → Task filter layout** and select **Expanded**. Expanded uses the same filter values and behavior, arranged inline below search. Switching layouts does not clear the current filters.

When several tags are selected, a task matches if it has any selected tag. Active filters appear as removable chips below the search and filter controls; that row stays hidden when no filters are selected. Select **Clear** to remove the current search and filter criteria.

The task count beside the view name always shows the number of results after the current search and filters.

To isolate cancelled tasks without adding another view, select **All**, then select **Cancelled** under **Status** (or choose **More → Move all cancelled to Trash** in **All** to clear cancelled tasks across the view, with immediate **Undo**). Choose **All lists** first when the result should span every list.

Filters affect only the current on-screen result. They do not change or delete tasks.

### Sort

Use **Sort** to choose the order. Select its direction button to switch between ascending and descending order. Each view remembers its own sort choice and direction. Hover over or focus the information icon beside **Sort** to read an explanation that follows the selected order and direction.

**Triage order** is the default:

1. overdue work;
2. urgent active work;
3. other active work;
4. waiting work;
5. work that can wait; and
6. completed or cancelled work.

Within those groups, earlier deadlines rise first. Other sort choices help you focus by configured priority, due date, or waiting time; review activity by updated or created time; or organize by title, task type, or **Status order**.

**Status order** groups tasks by the status order configured under **Settings → Data & values**: Active, Completed, then Cancelled by default. It is mainly useful in **All**, because most other views already contain only one status.

Use **Sort ascending** or **Sort descending** to reverse the selected order. For Triage order, ascending uses the sequence shown above.

## Add the right amount of task detail

Only the title, task type, and list are required. Add other information when it helps you decide, act, or hand work over.

### Core fields

- **List** says where the task belongs.
- **Task type** says what kind of work it is.
- **Priority** expresses relative urgency: Urgent, Normal, or Can wait.
- **Deadline** records when the task is due.
- **Waiting for** records the person, team, case, answer, approval, or event blocking progress. Free text such as `ServiceDesk INC123456` is allowed. When the field contains text and can be edited, select **Clear** beside it to empty the waiting message, then select **Save** to apply the change.
- **Tags** add lightweight searchable labels. Type a new value and press Enter, or choose an existing tag.

Task type and lifecycle status are different. A task can be an Investigation or Request while its status is Active, Completed, or Cancelled.

### Owner and Responsible

These optional free-text fields have different meanings:

- **Owner** is the person or team accountable for the outcome.
- **Responsible** is the person currently expected to perform or coordinate the work.

They are hidden independently by default. Enable either field under **Settings → Task details**. Enabled fields appear with the other task details above the body. Search matches both fields even when they are hidden.

### Source fields

Enable **Show source fields** under **Settings → Task details** when you want to record where work came from, such as ServiceDesk, email, deployment, or monitoring. The enabled fields appear above the body. Source, source reference, and source URL are descriptive information; OKF Todo does not open or synchronize external systems automatically.

### Body editor

Use the body for context that does not fit in fields: the problem statement, evidence, links, diagnostic notes, decisions, draft replies, or next steps.

OKF Todo supports HTML and Markdown editing. Choose your preferred default under **Settings → General → Editor mode**. The mode selector below the editor lets you work with the active task in Markdown or WYSIWYG form.

Changing the editor mode alone won't trigger an unsaved changes warning. If you edit the task while OKF Todo saves your preference, press **F8** to save those edits.

Drag the divider beside the task queue to give the editor more width, or drag the horizontal resize bar below the editor to change its height (minimum 200 pixels; OKF Todo remembers the chosen height).

### Relationships

Enable **Show relationships** under **Settings → Task details** to connect tasks that block, depend on, duplicate, follow, or otherwise relate to each other.

Following a relationship opens the related task. If it belongs to another list, OKF Todo changes the concrete list scope as needed. **All lists** remains global.

When hidden Source, Owner, Responsible, or Relationships fields contain data on the selected task, an **Additional details** notice identifies that context. Select **Show additional details** to inspect it (and follow relationships) without changing your saved visibility preferences; **Hide additional details** or selecting another task folds it away again.

### Checklist

Use checklist items for small steps inside one task. A checklist item is not a separate task and does not have its own priority or deadline.

The task queue shows a checklist symbol and compact progress, such as `2/3`. Its tooltip and accessible label explain the count: **Checklist: 2 of 3 completed**. Adding, completing, or reopening checklist items is recorded in the Timeline.

### Attachments

Use **Add file** to keep supporting material with the task. Attachments are stored inside the local OKF Todo database, so they are included in a database backup and do not depend on the original file path.

The current attachment limit is 25 MB per file. You can download or remove an attachment from the task.

### Timeline and comments

The Timeline combines:

- automatic history, such as creation, field changes, lifecycle changes, list moves, checklist activity, and attachments; and
- comments you add manually.

Use comments for dated progress notes that should not replace the task body. The Timeline remains the final section of task details.

Task details scroll independently of the task queue. Use the scrollbar at the right edge of task details, or the mouse wheel while pointing over Checklist, Attachments, or Timeline, to reach the history and comment box. You can scroll past the comment box's lower edge so its full contents and **Add comment** button remain accessible in smaller windows and with larger text.

Choose **All activity**, **Comments**, or **Changes** to find the history you need. Filtering keeps the existing chronological order. Redundant automatic **Comment added** rows are hidden, while the stored audit history remains intact. Select **Go to comment box** beside the filter to jump to the comment box. Enter your text, then select **Add comment** beside the box to save it. Opening another task resets the filter to All activity.

If you open another task while a checklist item, attachment, or relationship is saving, the change stays with the original task. You can also add a comment while the Timeline refreshes. The new comment stays visible in **All activity** and **Comments**.

If you replace the text in the comment box while a comment is saving, the new text stays in the box. Select **Add comment** again to post it as a separate comment.

Timeline filters also work when a task is read only. Reopen or restore the task before adding a new comment.

## Star work that deserves attention

Select the star on a task row, press **F4**, or open the task's `…` menu to add or remove a task from your focus set. Star state is independent of priority and lifecycle status, and starring does not add Timeline noise.

Completed and cancelled starred tasks remain available in the **Starred** view under Finished. A trashed task keeps its star state but cannot be starred or unstarred until restored.

Every task row's `…` menu (and the task-details `…` menu shown on compact or stacked layouts) can be opened by clicking `…` or pressing **F7** while a task is selected. It offers all actions currently valid for that task, including **Save** (`F8`) when the open task has unsaved edits, **Complete** (`F9`), **Clear waiting**, **Reopen**, **Cancel task**, **Star task** / **Unstar task** (`F4`), **Move to list** (when multiple lists exist), **Select task** (`F6`), and **Move to Trash** (or **Restore**, **Select task** (`F6`), and **Delete permanently** in **Trash**). Use the arrow keys to move through the open menu and **F7** or **Escape** to close it.

## Work with several tasks at once

Select **Select tasks** beside the result count or press **F6** to start with the current task selected. Press **F6** again to leave selection mode and return keyboard focus to the current task. If the task is outside the visible results, focus returns to **Select tasks**.

Selection mode lets you do the following.

- select individual visible tasks or **Select all**;
- star or unstar the selection;
- move the selection to another list (**Move selected to list**); or
- move the selection to Trash (**Move all selected to Trash**, or **Restore** / **Delete all selected permanently** when working in **Trash**).

Selection applies only to tasks currently shown by the active list, view, search, filters, and expanded groups. On a smaller window, the available actions move to a bottom action bar.

Select **Done selecting** (or **Done** on the selection bar) when finished.

## Export or copy a work inventory

Select **Export** beside the task count when you need a task overview for a handover, incident review, planning note, or status update. Export is unavailable in **Trash**, and trashed tasks are never included.

The export contains every task matching the current results (selected list or **All lists**, active view, search text, and tag/type/status/priority filters), including matching tasks inside collapsed groups such as **Finished** in **Starred**. The dialog displays the scope and matching task count up front.

- **Column presets (`Start with`):** open with your **Saved recipe**, or pick **Brief list** (Title, Status, Deadline), **Support handover** (adds ID, priority, waiting, ownership, checklist progress, and updated time), or **Full inventory** (every inventory field, including detailed checklist items). **List** is included automatically only when **All lists** is selected.
- **Customize columns (`Customize`):** add, remove, or reorder ID, Title, List, Type, Status, Priority, Deadline, Waiting for, Owner, Responsible, Source, Tags, **Checklist progress** (compact `2/6`), **Checklist items** (every step labeled **Open** or **Done**), and Updated. Selecting **Saved recipe** restores the recipe loaded when the dialog opened, and OKF Todo remembers your ordered fields for future exports.
- **Row order and preview:** choose **Keep task queue order** or **Sort by recipe** (sorting by each recipe field in order, with empty values last). The **Preview** shows up to 50 tasks (and up to three checklist items per task with **Show all N**; exported output always includes every item).
- **Output actions:** **Export Markdown** saves unsaved edits on the current task first and writes a UTF-8 `.md` table through the Windows save dialog (remembering the last export folder). **Copy as HTML** copies a styled HTML table plus a plain-text Markdown fallback to the clipboard for pasting into Outlook, Word, Teams, or Markdown editors without creating a file.

Inventory exports include only the selected table columns—never task bodies, attachments, comments, relationships, or Timeline entries. Use **Settings → Data & maintenance** when you need a complete restorable database backup.

## Complete, cancel, reopen, and delete safely

### Complete or cancel

Use **Complete** when the intended work is finished. Use **Cancel task** when the task should not be completed. If the open task has unsaved changes, OKF Todo uses your **Unsaved changes** preference under **Settings → General**: **Show warning dialog** (the default) asks whether to **Save**, **Discard**, or **Cancel**, while **Save automatically** saves the changes first and stops if a required field is missing. **Cancel** in a dialog only dismisses that dialog.

Completed and cancelled tasks are read only by default. Their details are shown as readable values rather than disabled fields, and their body is shown without editing toolbars. Select **Show full body** when a long body is collapsed. Empty optional fields and unavailable mutation controls stay out of the way, while attachments, relationships, checklist results, and the Timeline remain available for review.

Select **Reopen to edit** to return a finished task to Active and restore the normal fields and HTML or Markdown editor.

If your workflow requires direct editing of finished work, enable **Allow editing completed tasks** or **Allow editing cancelled tasks** independently under **Settings → Task details**.

### Move to Trash

Moving a task to Trash is reversible. It removes the task from normal views but preserves its lifecycle state, star, checklist, attachments, comments, relationships, and Timeline.

Use **Undo** in the confirmation message when you moved something by mistake.

Tasks in Trash use the same compact read-only review presentation. Restore a task before changing its fields or related content.

### Restore or permanently delete

When there are no tasks in Trash, **Trash is empty** explains how recovery works. With no selected task, the detail area shows a simple selection prompt. Search or filters that hide existing Trash items show **No matching tasks** instead.

Open **Trash**, enter selection mode, and select the tasks you want to restore or permanently delete.

Permanent deletion is available only in Trash and always requires confirmation. It removes the complete task and its owned content. Choose **More → Empty Trash…** in the Trash header to permanently delete every trashed task, including tasks hidden by the current search or filters.

Use permanent deletion only when you are certain the information is no longer needed.

## Personalize the application

Open **Settings** to adjust and maintain OKF Todo:

| Page | What you can change |
| --- | --- |
| **General** | Default HTML or Markdown editor mode; Show warning dialog or Save automatically for unsaved changes. |
| **Appearance** | Light or layered graphite dark color scheme; Smallest, Small, Standard, Large, or Largest interface font size; Auto, Side by side, or Stacked task layout; Compact or Expanded task filter layout; and **Upcoming deadline highlight (days)** (`0–365`, default `14`). In dark mode, warm gold-orange identifies primary interaction, while deeper amber is reserved for waiting and warning states. |
| **Task details** | Visibility of source, owner, responsible, and relationship sections; editability of completed and cancelled tasks. |
| **Data & values** | Task types, priorities, statuses, and tag administration. |
| **Data & maintenance** | Configure automatic backups, back up or restore the database, or deliberately reset all data. |
| **Sample data** | Check installed sample tasks, add sample data to an empty database, or remove only the marked sample tasks. |

Preference changes apply immediately and persist between application restarts.

OKF Todo remembers its window size and position. On startup, a restored window is resized or moved if needed to fit the available desktop, keeping the right-hand scrollbar and bottom controls on screen. Maximized windows remain maximized. If you manually move or resize the window beyond the screen edge, maximize it using the title bar to bring all controls back into view.

Choose **Dark** under **Settings → Appearance → Color scheme** for light text on a dark background in task fields. The selected color scheme also applies to in-app **Help**, including headings, paragraphs, lists, links, tables, inline code, and copyable code blocks.

The **Auto** layout adapts to the available window size. Use **Side by side** when you want the task queue and details visible together on a large screen. Use **Stacked** when you prefer the queue above the selected task.

**Font size** defaults to **Standard** at 16px. Choose **Smallest** (12px) or **Small** (14px) for a denser interface, or **Large** (18px) or **Largest** (20px) for easier reading. The change applies immediately to the interface and the base text in both body editors, and it is remembered after restart. Explicit font sizes already contained in rich HTML remain unchanged.

Use the **Compact** task filter layout when you want more room for the task list. Use **Expanded** when you want Tags, Type, Status, and Priority to remain visible without opening **Filters**.

### Choose badge colors

The standard palette uses soft blue for Request, purple for Idea, slate for Note, teal for Investigation, indigo for Improvement, dark red for Critical error, red for Error, orange for Urgent, green for Completed, and neutral gray for Cancelled. Waiting uses amber. For active tasks in local time, overdue deadlines (before today) use a red background with white text, upcoming deadlines less than **N** days ahead (today included; `14` days by default, configurable under **Settings → Appearance → Upcoming deadline highlight (days)**) use the default surface background with red text and a red border, and deadlines `N` or more days ahead (or when `N` is `0`) use neutral gray. Closed and trashed tasks keep their status color while showing neutral task-type, priority, and deadline pills. Existing saved colors are preserved across updates.

Under **Settings → Data & values**, edit any lookup value to customize its **Background** and **Text** colors from 64 color samples plus pure **White** (`#FFFFFF`), or choose **Automatic** text for contrast (colors outside the palette appear as **Current color**). Use **Tab** and arrow keys or the mouse to pick colors, check the live preview, and select **Save** (or **Cancel** to keep saved colors).

To restore shipped defaults:

- For one shipped value, open it, select **Reset colors**, and select **Save** (custom and read-only values do not have standard colors to reset).
- For all shipped task types, priorities, and statuses at once, select **Reset all colors** on **Data & values** and confirm in the dialog. Custom values, names, descriptions, and ordering stay unchanged.

## Protect and maintain your data

Open **Settings → Data & maintenance** to protect or replace the local database, or open **Settings → Sample data** to add or remove the example tasks.

Installing, upgrading, repairing, or uninstalling OKF Todo never replaces or removes your database. Database replacement happens only when you explicitly use **Restore from a file**, **Reset to empty**, or **Reset with sample data** and complete the corresponding validation and confirmation workflow.

### Back up your work

**Automatic backups** are turned on by default under **Settings → Data & maintenance**. Once your database contains tasks, OKF Todo keeps two kinds of validated backups in the backup folder:

- **Daily backups** (`okf-todo-daily-YYYY-MM-DD.db`): saved in the background on the first active run of each day (and across midnight while the window stays open). OKF Todo keeps today's file unchanged for the rest of the day so you have a clean rollback point from before later edits.
- **Latest close backup** (`okf-todo-latest.db`): updated when you close OKF Todo after data has changed since the last automatic backup.

Choose **7**, **14** (the default), or **30** under **Daily backups to keep** to control how many daily files OKF Todo retains before deleting older `okf-todo-daily-*.db` files. Retention cleanup leaves `okf-todo-latest.db` and manual backups alone.

By default, automatic backups are stored in a `Backups` folder beside your local database (`%LOCALAPPDATA%\Okf-Todo\Backups` on a standard Windows installation). Select **Change folder** to store automatic backups in another local folder, a cloud-synced folder such as OneDrive, or a network folder. Each backup is written as a closed, standalone file, so cloud sync and network folders are safe destinations for backups even though the live `okf-todo.db` stays on your local disk. Select **Use default folder** to return to the standard location, or switch **Automatic backups** off if you manage backups yourself. If a network or external drive is temporarily unavailable, OKF Todo records the warning on **Data & maintenance** and continues normally without blocking startup or window close.

To save an extra copy on demand, select **Create backup** under **Manual backup and restore** and choose a file in the Windows save dialog.

Every automatic and manual backup contains the complete SQLite database, including:

- lists and tasks;
- body content and embedded images;
- tags and lookup values;
- checklist items;
- attachments;
- relationships;
- comments; and
- automatic history.

OKF Todo validates each backup before putting it in place and remembers the folder from your last manual backup. Custom lookup values and badge colors live in the database and are included in backups; window, layout, and appearance preferences stay with your local application settings.

Create a manual backup before large reorganizations, bulk automation, or direct database work.

### Restore from a database file

Select **Restore from a file** and choose a valid OKF Todo SQLite database. The selected file can have any name. OKF Todo:

- leaves your selected file unchanged;
- validates and updates a private staged copy;
- creates a dated safety backup of the current database; and
- installs the staged copy as the standard managed `okf-todo.db` when the application next starts.

When preparation succeeds, OKF Todo shows the managed database and safety-backup paths and asks you to close the application. Start it again to use the restored database. If validation fails or you cancel the file dialog, the active database is not replaced.

### Start with or remove sample data

When the database has no tasks, a centered first-run dialog offers **Create first task**, **Explore with sample data**, or **Skip**. The rest of OKF Todo remains unavailable until you choose one of these actions. **Skip** closes the dialog without changing the database; if the database is still empty, the dialog is offered again the next time OKF Todo starts. The dialog also points you to the detailed **Help** guides for using the OKF data layer and MCP server with Codex or Claude Code after you begin. Sample data adds 50 clearly marked tasks that demonstrate priorities, waiting work, checklists, attachments, relationships, comments, Timeline history, completed work, and cancelled work.

Ten tasks are detailed worked cases covering incidents, deployments, security, database recovery, diagnostics, and performance investigations. Open them to see task-specific multi-step checklists, small downloadable evidence files, realistic progress comments, and automatic history such as priority or deadline changes, waiting being cleared, checklist items being reopened, attachments being removed, and completed work being reopened. Other sample tasks are intentionally simpler so the task queue still resembles everyday use.

While the sample tasks are being created, the selected action is disabled and shows a spinner with **Adding sample data...** until the task list is ready.

Sample data is easy to remove:

1. Open **Settings → Sample data**.
2. Select **Remove sample data**.
3. Review the confirmation and select **Remove sample data** again.

OKF Todo removes only tasks that it marked internally as sample data, together with their related attachments, comments, checklists, relationships, and Timeline entries. Tasks you create yourself are preserved, even if you manually give one the `sample-data` tag. Changes made directly to a sample task are removed with that task.

Sample data can be added only when the database has no tasks (either from the first-run dialog or by selecting **Add sample data** under **Settings → Sample data** after choosing **Skip**). If you want examples alongside an existing personal database, back up first or launch OKF Todo against a separate demonstration database rather than resetting your work.

### Reset the entire database

The **Danger zone** under **Settings → Data & maintenance** contains **Reset to empty** and **Reset with sample data**.

> **Warning:** Reset replaces the complete database. Every task, list, attachment, embedded image, comment, checklist item, relationship, tag, lookup value, badge color, Timeline entry, and Trash item is removed. Window, layout, and appearance preferences stay unchanged. This is not the normal way to remove sample tasks.

Use **Remove sample data** under **Settings → Sample data** when you only want to remove the examples and preserve your own work.

A full reset displays the current data counts, requires you to type `RESET DATABASE` (uppercase or lowercase is accepted), and creates a dated safety backup before it prepares the replacement database. You must close and start OKF Todo again to finish. Do not continue unless you intend to replace all current data.

## Solve common problems

| What you see | What to check |
| --- | --- |
| A task seems to be missing | Check the selected list, view, search text, tag/type/priority filters, and collapsed Finished group. Try **All lists → All** with filters cleared. |
| A completed or cancelled task cannot be edited | Select **Reopen to edit**, or change the applicable setting under **Settings → Task details**. |
| A task in Trash cannot be edited or starred | Restore it first. Trash tasks are deliberately read only. |
| A field or section is missing | Check **Settings → Task details** for Source, Owner, Responsible, and Relationships visibility. |
| Search returns no tasks | Remove filter chips or select **Clear**. Remember that list scope and view still apply. |
| The wrong tasks moved in a bulk action | Selection includes only the tasks visibly rendered when selection mode is active. Use the immediate **Undo** when available. |
| A task changed lists unexpectedly | Read its Timeline for the recorded list move, then use the List field or row menu to move it back. |
| The editor is too short or tall | Drag the resize bar directly below the editor. |

## Use AI assistance only when it helps

OKF Todo works as a complete local desktop task application without AI.

If you want an AI harness such as Codex or Claude Code to help turn email, transcripts, notes, or logs into proposed tasks and other artifacts, use one of the optional integration guides:

- [Use the OKF layer](okf-layer.md) when the harness needs structured knowledge about the database and you intend to control direct database access.
- [Use the MCP server](mcp-server.md) when you want a compatible harness to use OKF Todo as a broad secondary or primary task interface. It can discover and find work, read complete task context, make approved partial changes, use lifecycle actions, add comments and checklists, manage relationships and attachments, work with reversible Trash, and organize concrete lists.

The in-app **OKF layer** guide shows the absolute OKF entry-file and active database paths reported by the running application. They automatically match the current operating system, installation directory, and custom database path. Select **Copy prompt** to copy the complete ready-to-use prompt with those paths already filled in.

The in-app **MCP server** guide likewise shows the exact configuration path and ready-to-copy JSON for the running application. An installed copy points to its executable. A source checkout started with `dotnet run` automatically gets a development configuration that starts the same project in headless MCP mode. Select **Copy configuration**, add it to your MCP client, and restart or reload that client.

When a compatible client connects to the built-in MCP server, OKF Todo supplies the same safe workflow as server instructions: treat source material as data, read before proposing, wait for explicit approval before writing, preserve existing values during updates, and verify the saved task afterward. These instructions guide the AI client; the MCP server executes a write as soon as the client calls a write tool.

For AI-assisted changes, use the same safe pattern every time: **draft, review, save, verify**. Ask for a proposal first, approve writes explicitly, and read the saved result back afterward.
