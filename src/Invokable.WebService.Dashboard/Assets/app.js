(function () {
    'use strict';

    var state = {
        jobs: [],
        selectedJobId: null,
        tasks: [],
        selectedTaskId: null,
        tasksFilter: 'All',
        executeJobId: null,
        optionsJobId: null,
        sortColumn: null,
        sortDirection: 'desc',
        journalErrorsOnly: false,
        openTraces: {}
    };

    var healthPath = document.body.getAttribute('data-health-path') || '/health';

    var lastJobsHtml = null;
    var lastTasksHtml = null;
    var lastChartHtml = null;
    var refreshScheduled = false;
    var eventSource = null;

    var elements = {
        healthBadge: document.getElementById('health'),
        errorBox: document.getElementById('error'),
        jobsEmpty: document.getElementById('jobs-empty'),
        jobList: document.getElementById('job-list'),
        tasksTitle: document.getElementById('tasks-title'),
        taskFilters: document.getElementById('task-filters'),
        detailPlaceholder: document.getElementById('detail-placeholder'),
        tasksContent: document.getElementById('tasks-content'),
        tasksEmpty: document.getElementById('tasks-empty'),
        taskRows: document.getElementById('task-rows'),
        taskTableHead: document.querySelector('#task-table thead'),
        taskChart: document.getElementById('task-chart'),
        infoButton: document.getElementById('info-button'),
        infoDialog: document.getElementById('info-dialog'),
        infoContent: document.getElementById('info-content'),
        infoClose: document.getElementById('info-close'),
        statusJobs: document.getElementById('status-jobs'),
        statusRuns: document.getElementById('status-runs'),
        statusConnection: document.getElementById('status-connection'),
        statusRefresh: document.getElementById('status-refresh'),
        executeDialog: document.getElementById('execute-dialog'),
        executeJobId: document.getElementById('execute-job-id'),
        executeParameters: document.getElementById('execute-parameters'),
        executeArguments: document.getElementById('execute-arguments'),
        executeError: document.getElementById('execute-error'),
        executeRun: document.getElementById('execute-run'),
        executeCancel: document.getElementById('execute-cancel'),
        optionsDialog: document.getElementById('options-dialog'),
        optionsJobId: document.getElementById('options-job-id'),
        optionsName: document.getElementById('options-name'),
        optionsEnabled: document.getElementById('options-enabled'),
        optionsError: document.getElementById('options-error'),
        optionsSave: document.getElementById('options-save'),
        optionsCancel: document.getElementById('options-cancel')
    };

    function esc(value) {
        return String(value === null || value === undefined ? '' : value)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;')
            .replace(/'/g, '&#39;');
    }

    function fetchJson(url) {
        return fetch(url).then(function (response) {
            if (!response.ok) {
                throw new Error('Request failed: ' + response.status + ' ' + response.statusText);
            }
            return response.json();
        });
    }

    function findJob(jobId) {
        return state.jobs.filter(function (job) { return job.id === jobId; })[0] || null;
    }

    function findSelectedTask() {
        return state.tasks.filter(function (task) { return task.jobTaskId === state.selectedTaskId; })[0] || null;
    }

    function formatDuration(value) {
        if (!value) {
            return '—';
        }
        var parts = value.split(':');
        if (parts.length < 3) {
            return value;
        }
        var hours = parseInt(parts[0], 10);
        var minutes = parseInt(parts[1], 10);
        var seconds = parseFloat(parts[2]);
        if (hours > 0) {
            return hours + ' h ' + minutes + ' min';
        }
        if (minutes > 0) {
            return minutes + ' min ' + Math.round(seconds) + ' s';
        }
        return Math.round(seconds * 1000) / 1000 + ' s';
    }

    function formatTime(value) {
        if (!value) {
            return '—';
        }
        var date = new Date(value);
        var now = new Date();
        var sameDay = date.getFullYear() === now.getFullYear()
            && date.getMonth() === now.getMonth()
            && date.getDate() === now.getDate();
        return sameDay ? date.toLocaleTimeString() : date.toLocaleDateString() + ' ' + date.toLocaleTimeString();
    }

    function shortId(value) {
        return value ? String(value).substring(0, 8) : '—';
    }

    function statusBadge(status) {
        var name = status || 'none';
        return '<span class="status-badge status-' + esc(String(name).toLowerCase()) + '">' + esc(name) + '</span>';
    }

    function jobDotClass(job) {
        if (job.runningTasks > 0) {
            return 'dot-running';
        }
        if (job.pendingTasks > 0) {
            return 'dot-pending';
        }
        return 'dot-idle';
    }

    function renderHealth() {
        fetchJson(healthPath).then(function (health) {
            elements.healthBadge.textContent = health.status;
            elements.healthBadge.className = 'health-badge health-' + String(health.status || '').toLowerCase();
        }).catch(function () {
            elements.healthBadge.textContent = 'unreachable';
            elements.healthBadge.className = 'health-badge health-unreachable';
        });
    }

    function renderJobs() {
        var html = '';
        state.jobs.forEach(function (job) {
            var selected = job.id === state.selectedJobId ? ' selected' : '';
            var counts = '';
            if (job.runningTasks > 0) {
                counts += '<span class="count count-running" title="running executions">' + job.runningTasks + '</span>';
            }
            if (job.pendingTasks > 0) {
                counts += '<span class="count count-pending" title="queued executions">' + job.pendingTasks + '</span>';
            }
            var disabled = job.enabled === false;
            var countsHtml = counts;
            if (disabled) {
                countsHtml += '<span class="count count-disabled" title="The job is disabled">Disabled</span>';
            }
            html += '<div class="job-item' + selected + (disabled ? ' job-disabled' : '') + '" data-job-id="' + esc(job.id) + '" title="Job ID: ' + esc(job.id) + '">'
                + '<span class="job-dot ' + jobDotClass(job) + '"></span>'
                + '<div class="job-info">'
                + '<div class="job-id">' + esc(job.name || job.id) + '</div>'
                + '<div class="job-target">' + esc(job.targetType || '?') + '.' + esc(job.targetMethod) + '</div>'
                + '</div>'
                + '<div class="job-counts">' + countsHtml + '</div>'
                + '<button type="button" class="options-button" data-options-id="' + esc(job.id) + '" title="Job options">⚙</button>'
                + '<button type="button" class="execute-button" data-execute-id="' + esc(job.id) + '" title="Execute job">▶</button>'
                + '</div>';
        });
        if (state.jobs.length === 0) {
            elements.jobsEmpty.classList.remove('hidden');
        } else {
            elements.jobsEmpty.classList.add('hidden');
        }
        if (html === lastJobsHtml) {
            return;
        }
        lastJobsHtml = html;
        elements.jobList.innerHTML = html;
    }

    function renderTasks() {
        if (!state.selectedJobId) {
            elements.tasksTitle.textContent = 'Job Tasks';
            elements.taskFilters.classList.add('hidden');
            elements.detailPlaceholder.classList.remove('hidden');
            elements.tasksContent.classList.add('hidden');
            return;
        }

        var job = findJob(state.selectedJobId);
        elements.tasksTitle.textContent = 'Job Tasks — ' + (job ? (job.name || job.id) : state.selectedJobId);
        elements.taskFilters.classList.remove('hidden');
        elements.detailPlaceholder.classList.add('hidden');
        elements.tasksContent.classList.remove('hidden');

        var tasks = state.tasks.filter(function (task) {
            return state.tasksFilter === 'All' || task.status === state.tasksFilter;
        });
        if (state.sortColumn) {
            var direction = state.sortDirection === 'asc' ? 1 : -1;
            tasks = tasks.slice().sort(function (left, right) {
                var leftValue = sortValue(left, state.sortColumn);
                var rightValue = sortValue(right, state.sortColumn);
                if (leftValue < rightValue) {
                    return -direction;
                }
                if (leftValue > rightValue) {
                    return direction;
                }
                return 0;
            });
        }

        var html = '';
        tasks.forEach(function (task) {
            var selected = task.jobTaskId === state.selectedTaskId ? ' selected' : '';
            var cancellable = task.status === 'Running' || task.status === 'Pending';
            html += '<tr class="task-row' + selected + '" data-task-id="' + esc(task.jobTaskId) + '">'
                + '<td class="mono" title="' + esc(task.jobTaskId) + '">' + esc(shortId(task.jobTaskId)) + '</td>'
                + '<td>' + statusBadge(task.status) + '</td>'
                + '<td>' + esc(task.state || '—') + '</td>'
                + '<td class="mono" title="' + esc(new Date(task.signalDate).toISOString()) + '">' + esc(formatTime(task.signalDate)) + '</td>'
                + '<td class="mono" title="' + esc(task.startDate ? new Date(task.startDate).toISOString() : '') + '">' + esc(formatTime(task.startDate)) + '</td>'
                + '<td class="mono" title="' + esc(task.endDate ? new Date(task.endDate).toISOString() : '') + '">' + esc(formatTime(task.endDate)) + '</td>'
                + '<td class="mono">' + esc(formatDuration(task.totalDuration || task.executionDuration)) + '</td>'
                + '<td class="row-actions">'
                + (cancellable ? '<button type="button" class="cancel-button" data-cancel-id="' + esc(task.jobTaskId) + '" title="Cancel execution">✕</button>' : '')
                + '</td>'
                + '</tr>';
            if (task.jobTaskId === state.selectedTaskId) {
                html += renderJournalRow(task);
            }
        });
        if (tasks.length === 0) {
            elements.tasksEmpty.classList.remove('hidden');
        } else {
            elements.tasksEmpty.classList.add('hidden');
        }
        if (html !== lastTasksHtml) {
            lastTasksHtml = html;
            elements.taskRows.innerHTML = html;
        }
        updateSortHeaders();
        renderChart();
    }

    function sortValue(task, column) {
        switch (column) {
            case 'jobTaskId':
                return task.jobTaskId || '';
            case 'status':
                return task.status || '';
            case 'state':
                return task.state || '';
            case 'signalDate':
                return task.signalDate || '';
            case 'startDate':
                return task.startDate || '';
            case 'endDate':
                return task.endDate || '';
            case 'duration':
                return parseDurationSeconds(task.totalDuration || task.executionDuration);
            default:
                return '';
        }
    }

    function parseDurationSeconds(value) {
        if (!value) {
            return 0;
        }
        var parts = String(value).split(':');
        if (parts.length === 3) {
            return parseInt(parts[0], 10) * 3600 + parseInt(parts[1], 10) * 60 + parseFloat(parts[2]);
        }
        return parseFloat(parts[0]) || 0;
    }

    function updateSortHeaders() {
        elements.taskTableHead.querySelectorAll('th[data-sort]').forEach(function (header) {
            var active = header.getAttribute('data-sort') === state.sortColumn;
            header.classList.toggle('sorted', active);
            header.classList.toggle('asc', active && state.sortDirection === 'asc');
            header.classList.toggle('desc', active && state.sortDirection === 'desc');
        });
    }

    function renderChart() {
        var tasks = state.tasks.slice().reverse();
        var points = [];
        var failedIndexes = [];
        var maxSeconds = 0;
        tasks.forEach(function (task, index) {
            var seconds = parseDurationSeconds(task.totalDuration || task.executionDuration);
            points.push(seconds);
            if (seconds > maxSeconds) {
                maxSeconds = seconds;
            }
            if (task.status === 'Failed') {
                failedIndexes.push(index);
            }
        });

        var html = '';
        if (points.length >= 2) {
            var width = 100;
            var height = 30;
            var step = width / (points.length - 1);
            var path = '';
            var markers = '';
            points.forEach(function (seconds, index) {
                var x = (index * step).toFixed(2);
                var y = (height - (maxSeconds > 0 ? (seconds / maxSeconds) * (height - 2) : 0) - 1).toFixed(2);
                path += (index === 0 ? 'M' : 'L') + x + ',' + y;
                if (failedIndexes.indexOf(index) !== -1) {
                    markers += '<circle cx="' + x + '" cy="' + y + '" r="2" fill="var(--error)" />';
                }
            });
            var successCount = tasks.filter(function (task) { return task.status === 'Completed'; }).length;
            var rate = Math.round((successCount / tasks.length) * 100);
            html = '<div class="chart-header"><span class="chart-title">Duration of the last ' + points.length + ' executions</span>'
                + '<span class="chart-rate">' + rate + '% successful</span></div>'
                + '<svg class="sparkline" viewBox="0 0 ' + width + ' ' + height + '" preserveAspectRatio="none"><path d="' + path + '" fill="none" stroke="var(--running)" stroke-width="1.5" />' + markers + '</svg>';
        }

        elements.taskChart.classList.toggle('hidden', html === '');
        if (html !== lastChartHtml) {
            lastChartHtml = html;
            elements.taskChart.innerHTML = html;
        }
    }

    function elapsedAt(task, entry) {
        if (!task.startDate || !entry.timestamp) {
            return '—';
        }
        var seconds = (new Date(entry.timestamp) - new Date(task.startDate)) / 1000;
        if (seconds < 0) {
            seconds = 0;
        }
        return formatElapsed(seconds);
    }

    function formatElapsed(seconds) {
        if (seconds < 1) {
            return Math.round(seconds * 1000) + ' ms';
        }
        if (seconds < 60) {
            return (Math.round(seconds * 10) / 10) + ' s';
        }
        var minutes = Math.floor(seconds / 60);
        var rest = Math.round(seconds - minutes * 60);
        if (rest === 60) {
            minutes += 1;
            rest = 0;
        }
        if (minutes < 60) {
            return minutes + ' min ' + rest + ' s';
        }
        var hours = Math.floor(minutes / 60);
        return hours + ' h ' + (minutes - hours * 60) + ' min';
    }

    function renderJournalRow(task) {
        var entries = task.journal || [];
        var shown = state.journalErrorsOnly
            ? entries.filter(function (entry) { return entry.level === 'Error' || entry.level === 'Warning'; })
            : entries;
        var body = '';
        if (shown.length === 0) {
            body = '<div class="empty">' + (entries.length === 0
                ? 'No journal entries recorded for this job task.'
                : 'No error or warning entries recorded for this job task.') + '</div>';
        } else {
            var rows = '';
            shown.forEach(function (entry) {
                var traceKey = task.jobTaskId + ':' + entry.timestamp;
                var messageCell = esc(entry.message);
                if (entry.stackTrace) {
                    var open = state.openTraces[traceKey] ? ' open' : '';
                    messageCell += '<details class="trace-details"' + open + ' data-trace-key="' + esc(traceKey) + '">'
                        + '<summary>Stack trace</summary>'
                        + '<pre class="trace-pre">' + esc(entry.stackTrace) + '</pre>'
                        + '</details>';
                }
                rows += '<tr>'
                    + '<td class="mono">' + esc(formatTime(entry.timestamp)) + '</td>'
                    + '<td class="mono">' + esc(elapsedAt(task, entry)) + '</td>'
                    + '<td class="level level-' + esc(String(entry.level || '').toLowerCase()) + '">' + esc(entry.level) + '</td>'
                    + '<td>' + messageCell + '</td>'
                    + '</tr>';
            });
            body = '<table class="data-table">'
                + '<colgroup><col class="journal-col-timestamp"><col class="journal-col-elapsed"><col class="journal-col-level"><col></colgroup>'
                + '<thead><tr><th>Timestamp</th><th>Elapsed</th><th>Level</th><th>Message</th></tr></thead><tbody>' + rows + '</tbody></table>';
        }

        var header = '<div class="journal-inline-header"><span class="journal-inline-title">Journal (' + shown.length + '/' + entries.length + ')</span>'
            + '<button type="button" class="journal-filter' + (state.journalErrorsOnly ? ' active' : '') + '" data-journal-filter>'
            + (state.journalErrorsOnly ? 'Show all' : 'Errors only') + '</button></div>';

        return '<tr class="journal-row"><td colspan="8"><div class="journal-inline">' + header + body + '</div></td></tr>';
    }

    function renderStatusBar() {
        var running = state.jobs.reduce(function (sum, job) { return sum + (job.runningTasks || 0); }, 0);
        var queued = state.jobs.reduce(function (sum, job) { return sum + (job.pendingTasks || 0); }, 0);

        elements.statusJobs.textContent = state.jobs.length + ' job' + (state.jobs.length === 1 ? '' : 's');
        elements.statusRuns.textContent = running + ' running · ' + queued + ' queued';
        elements.statusRefresh.textContent = 'Last update ' + new Date().toLocaleTimeString();
    }

    function showError(error) {
        elements.errorBox.textContent = 'Could not load data: ' + error.message;
        elements.errorBox.classList.remove('hidden');
    }

    function refresh() {
        var jobsPromise = fetchJson('/api/dashboard/jobs').then(function (jobs) {
            state.jobs = jobs;
        });

        var tasksPromise = state.selectedJobId
            ? fetchJson('/api/dashboard/jobs/' + encodeURIComponent(state.selectedJobId) + '/tasks?limit=25').then(function (tasks) {
                state.tasks = tasks;
            })
            : Promise.resolve().then(function () {
                state.tasks = [];
            });

        Promise.all([jobsPromise, tasksPromise]).then(function () {
            elements.errorBox.classList.add('hidden');
            renderJobs();
            renderTasks();
            renderStatusBar();
        }).catch(showError);

        renderHealth();
    }

    elements.jobList.addEventListener('click', function (event) {
        var optionsButton = event.target.closest('.options-button');
        if (optionsButton) {
            openOptionsDialog(optionsButton.getAttribute('data-options-id'));
            return;
        }
        var executeButton = event.target.closest('.execute-button');
        if (executeButton) {
            openExecuteDialog(executeButton.getAttribute('data-execute-id'));
            return;
        }
        var item = event.target.closest('.job-item');
        if (!item) {
            return;
        }
        var jobId = item.getAttribute('data-job-id');
        state.selectedJobId = state.selectedJobId === jobId ? null : jobId;
        state.selectedTaskId = null;
        updateHash();
        refresh();
    });

    elements.taskRows.addEventListener('click', function (event) {
        var traceSummary = event.target.closest('.trace-details > summary');
        if (traceSummary) {
            var details = traceSummary.parentElement;
            var traceKey = details.getAttribute('data-trace-key');
            if (details.open) {
                delete state.openTraces[traceKey];
            } else {
                state.openTraces[traceKey] = true;
            }
            return;
        }
        var journalFilter = event.target.closest('[data-journal-filter]');
        if (journalFilter) {
            state.journalErrorsOnly = !state.journalErrorsOnly;
            renderTasks();
            return;
        }
        var cancelButton = event.target.closest('.cancel-button');
        if (cancelButton) {
            cancelTask(cancelButton.getAttribute('data-cancel-id'));
            return;
        }
        var row = event.target.closest('.task-row');
        if (!row) {
            return;
        }
        var taskId = row.getAttribute('data-task-id');
        state.selectedTaskId = state.selectedTaskId === taskId ? null : taskId;
        updateHash();
        renderTasks();
    });

    elements.taskTableHead.addEventListener('click', function (event) {
        var header = event.target.closest('th[data-sort]');
        if (!header) {
            return;
        }
        var column = header.getAttribute('data-sort');
        if (state.sortColumn === column) {
            state.sortDirection = state.sortDirection === 'asc' ? 'desc' : 'asc';
        } else {
            state.sortColumn = column;
            state.sortDirection = 'desc';
        }
        renderTasks();
    });

    elements.infoButton.addEventListener('click', function () {
        openInfoDialog();
    });

    elements.infoClose.addEventListener('click', function () {
        elements.infoDialog.close();
    });

    elements.infoDialog.addEventListener('close', function () {
        elements.infoContent.innerHTML = '<div class="empty">Loading…</div>';
    });

    async function openInfoDialog() {
        elements.infoDialog.showModal();
        try {
            var response = await fetch('/api/dashboard/pipeline');
            if (!response.ok) {
                throw new Error('Request failed: ' + response.status + ' ' + response.statusText);
            }
            renderPipelineInfo(await response.json());
        } catch (error) {
            elements.infoContent.innerHTML = '<div class="empty">Pipeline information could not be loaded: ' + esc(error.message) + '</div>';
        }
    }

    function renderPipelineInfo(pipeline) {
        var html = '<div class="pipeline-section"><div class="pane-header">Middleware</div>';
        if (pipeline.middleware.length === 0) {
            html += '<div class="empty">No middleware registered.</div>';
        } else {
            html += '<ol class="pipeline-list">';
            pipeline.middleware.forEach(function (item, index) {
                html += '<li><span class="pipeline-order">' + (index + 1) + '</span><span class="mono">' + esc(item.type) + '</span></li>';
            });
            html += '</ol>';
        }
        html += '</div><div class="pipeline-section"><div class="pane-header">Condition Groups</div>';
        if (pipeline.conditionGroups.length === 0) {
            html += '<div class="empty">No condition groups registered.</div>';
        } else {
            html += '<div class="condition-groups">';
            pipeline.conditionGroups.forEach(function (group) {
                html += '<div class="condition-group"><div class="mono condition-group-type">' + esc(group.type) + '</div><ul>';
                group.conditionTypes.forEach(function (conditionType) {
                    html += '<li class="mono">' + esc(conditionType) + '</li>';
                });
                html += '</ul></div>';
            });
            html += '</div>';
        }
        html += '</div>';
        elements.infoContent.innerHTML = html;
    }

    elements.taskFilters.addEventListener('click', function (event) {
        var chip = event.target.closest('.filter-chip');
        if (!chip) {
            return;
        }
        state.tasksFilter = chip.getAttribute('data-filter');
        elements.taskFilters.querySelectorAll('.filter-chip').forEach(function (item) {
            item.classList.toggle('selected', item === chip);
        });
        renderTasks();
    });

    var splitter = document.getElementById('splitter');
    var contentElement = document.querySelector('.content');
    var splitterDragging = false;

    splitter.addEventListener('pointerdown', function (event) {
        splitterDragging = true;
        splitter.setPointerCapture(event.pointerId);
        document.body.classList.add('resizing');
        event.preventDefault();
    });

    splitter.addEventListener('pointermove', function (event) {
        if (!splitterDragging) {
            return;
        }
        var maxWidth = contentElement.getBoundingClientRect().width - 380;
        var width = Math.min(Math.max(event.clientX, 220), Math.max(maxWidth, 220));
        contentElement.style.setProperty('--jobs-width', width + 'px');
    });

    function endSplitterDrag(event) {
        if (!splitterDragging) {
            return;
        }
        splitterDragging = false;
        if (event.pointerId !== undefined) {
            splitter.releasePointerCapture(event.pointerId);
        }
        document.body.classList.remove('resizing');
    }

    splitter.addEventListener('pointerup', endSplitterDrag);
    splitter.addEventListener('pointercancel', endSplitterDrag);

    function openExecuteDialog(jobId) {
        state.executeJobId = jobId;
        var job = findJob(jobId);
        var parameters = job ? (job.parameters || []) : [];
        if (parameters.length === 0) {
            elements.executeParameters.textContent = 'This job takes no arguments.';
        } else {
            elements.executeParameters.textContent = 'Arguments: ' + parameters.map(function (parameter) {
                return parameter.name + ' (' + parameter.type + ')';
            }).join(', ');
        }
        elements.executeParameters.classList.remove('hidden');
        elements.executeJobId.textContent = jobId;
        elements.executeArguments.value = '';
        elements.executeError.textContent = '';
        elements.executeError.classList.add('hidden');
        elements.executeDialog.showModal();
    }

    function closeExecuteDialog() {
        elements.executeDialog.close();
        state.executeJobId = null;
    }

    async function runJob() {
        var jobId = state.executeJobId;
        if (!jobId) {
            return;
        }

        var raw = elements.executeArguments.value.trim();
        var body = {};
        if (raw.length > 0) {
            try {
                body = { arguments: JSON.parse(raw) };
            } catch (error) {
                elements.executeError.textContent = 'Arguments are not valid JSON: ' + error.message;
                elements.executeError.classList.remove('hidden');
                return;
            }
        }

        try {
            var response = await fetch('/api/dashboard/jobs/' + encodeURIComponent(jobId) + '/execute', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(body)
            });
            if (!response.ok) {
                throw new Error('Execution failed: ' + response.status + ' ' + response.statusText);
            }
            closeExecuteDialog();
            scheduleRefresh();
        } catch (error) {
            elements.executeError.textContent = error.message;
            elements.executeError.classList.remove('hidden');
        }
    }

    async function cancelTask(jobTaskId) {
        try {
            await fetch('/api/dashboard/tasks/' + encodeURIComponent(jobTaskId) + '/cancel', { method: 'POST' });
        } catch (error) {
            // The live event stream reflects the actual state; a failed request surfaces on the next render.
        }
        scheduleRefresh();
    }

    function openOptionsDialog(jobId) {
        var job = findJob(jobId);
        state.optionsJobId = jobId;
        elements.optionsJobId.textContent = jobId;
        elements.optionsName.value = job ? (job.name || job.id) : jobId;
        elements.optionsEnabled.checked = job ? job.enabled !== false : true;
        elements.optionsError.textContent = '';
        elements.optionsError.classList.add('hidden');
        elements.optionsDialog.showModal();
    }

    function closeOptionsDialog() {
        elements.optionsDialog.close();
    }

    async function saveJobOptions() {
        var jobId = state.optionsJobId;
        if (!jobId) {
            return;
        }

        var name = elements.optionsName.value.trim();
        if (name.length === 0) {
            elements.optionsError.textContent = 'The name must not be empty.';
            elements.optionsError.classList.remove('hidden');
            return;
        }

        var body = { name: name, enabled: elements.optionsEnabled.checked };
        try {
            var response = await fetch('/api/dashboard/jobs/' + encodeURIComponent(jobId) + '/update', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify(body)
            });
            if (!response.ok) {
                var message = 'Update failed: ' + response.status + ' ' + response.statusText;
                try {
                    var payload = await response.json();
                    if (payload && payload.error) {
                        message = payload.error;
                    }
                } catch (parseError) {
                    // The error body is optional; the status line is enough.
                }
                throw new Error(message);
            }
            closeOptionsDialog();
            scheduleRefresh();
        } catch (error) {
            elements.optionsError.textContent = error.message;
            elements.optionsError.classList.remove('hidden');
        }
    }

    elements.executeRun.addEventListener('click', function () {
        runJob();
    });

    elements.executeCancel.addEventListener('click', function () {
        closeExecuteDialog();
    });

    elements.optionsSave.addEventListener('click', function () {
        saveJobOptions();
    });

    elements.optionsCancel.addEventListener('click', function () {
        closeOptionsDialog();
    });

    elements.optionsName.addEventListener('keydown', function (event) {
        if (event.key === 'Enter') {
            event.preventDefault();
            saveJobOptions();
        }
    });

    elements.executeDialog.addEventListener('close', function () {
        state.executeJobId = null;
    });

    function setConnectionState(state) {
        if (!elements.statusConnection) {
            return;
        }
        elements.statusConnection.textContent = state === 'live' ? 'live' : 'reconnecting…';
        elements.statusConnection.className = 'connection ' + (state === 'live' ? 'connection-live' : 'connection-reconnecting');
    }

    function scheduleRefresh() {
        if (refreshScheduled) {
            return;
        }
        refreshScheduled = true;
        setTimeout(function () {
            refreshScheduled = false;
            refresh();
        }, 50);
    }

    function connectEvents() {
        eventSource = new EventSource('/api/dashboard/events');
        eventSource.addEventListener('job', function () {
            scheduleRefresh();
        });
        eventSource.addEventListener('journal', function (event) {
            var payload = JSON.parse(event.data);
            var task = findSelectedTask();
            if (task && task.jobTaskId === payload.jobTaskId) {
                (task.journal = task.journal || []).push(payload);
                renderTasks();
            }
        });
        eventSource.onopen = function () {
            setConnectionState('live');
        };
        eventSource.onerror = function () {
            setConnectionState('reconnecting');
        };
    }

    function parseHash() {
        var hash = location.hash.replace(/^#/, '');
        if (!hash) {
            return;
        }
        hash.split('&').forEach(function (part) {
            var pair = part.split('=');
            if (pair[0] === 'job' && pair[1]) {
                state.selectedJobId = decodeURIComponent(pair[1]);
            }
            if (pair[0] === 'task' && pair[1]) {
                state.selectedTaskId = decodeURIComponent(pair[1]);
            }
        });
    }

    function updateHash() {
        var parts = [];
        if (state.selectedJobId) {
            parts.push('job=' + encodeURIComponent(state.selectedJobId));
        }
        if (state.selectedTaskId) {
            parts.push('task=' + encodeURIComponent(state.selectedTaskId));
        }
        var target = location.pathname + location.search + (parts.length > 0 ? '#' + parts.join('&') : '');
        if (location.pathname + location.search + location.hash !== target) {
            history.replaceState(null, '', target);
        }
    }

    parseHash();
    refresh();
    connectEvents();
})();
