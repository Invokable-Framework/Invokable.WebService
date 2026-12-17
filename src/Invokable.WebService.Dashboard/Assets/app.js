(function () {
    'use strict';

    var state = {
        jobs: [],
        selectedJobId: null,
        tasks: [],
        selectedTaskId: null
    };

    var healthPath = document.body.getAttribute('data-health-path') || '/health';

    var lastJobsHtml = null;
    var lastTasksHtml = null;
    var lastJournalHtml = null;
    var refreshScheduled = false;
    var eventSource = null;

    var elements = {
        healthBadge: document.getElementById('health'),
        errorBox: document.getElementById('error'),
        jobList: document.getElementById('job-list'),
        tasksTitle: document.getElementById('tasks-title'),
        detailPlaceholder: document.getElementById('detail-placeholder'),
        tasksContent: document.getElementById('tasks-content'),
        taskRows: document.getElementById('task-rows'),
        journalSection: document.getElementById('journal-section'),
        journalEmpty: document.getElementById('journal-empty'),
        journalTable: document.getElementById('journal-table'),
        journalRows: document.getElementById('journal-rows'),
        statusJobs: document.getElementById('status-jobs'),
        statusRuns: document.getElementById('status-runs'),
        statusConnection: document.getElementById('status-connection'),
        statusRefresh: document.getElementById('status-refresh')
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
        return value ? new Date(value).toLocaleTimeString() : '—';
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
            html += '<div class="job-item' + selected + '" data-job-id="' + esc(job.id) + '">'
                + '<span class="job-dot ' + jobDotClass(job) + '"></span>'
                + '<div class="job-info">'
                + '<div class="job-id">' + esc(job.id) + '</div>'
                + '<div class="job-target">' + esc(job.targetType || '?') + '.' + esc(job.targetMethod) + '</div>'
                + '</div>'
                + '<div class="job-counts">' + counts + '</div>'
                + '</div>';
        });
        if (html === lastJobsHtml) {
            return;
        }
        lastJobsHtml = html;
        elements.jobList.innerHTML = html;
    }

    function renderTasks() {
        if (!state.selectedJobId) {
            elements.tasksTitle.textContent = 'Job Tasks';
            elements.detailPlaceholder.classList.remove('hidden');
            elements.tasksContent.classList.add('hidden');
            elements.journalSection.classList.add('hidden');
            return;
        }

        var job = findJob(state.selectedJobId);
        elements.tasksTitle.textContent = 'Job Tasks — ' + (job ? job.id : state.selectedJobId);
        elements.detailPlaceholder.classList.add('hidden');
        elements.tasksContent.classList.remove('hidden');

        var html = '';
        state.tasks.forEach(function (task) {
            var selected = task.jobTaskId === state.selectedTaskId ? ' selected' : '';
            html += '<tr class="task-row' + selected + '" data-task-id="' + esc(task.jobTaskId) + '">'
                + '<td class="mono" title="' + esc(task.jobTaskId) + '">' + esc(shortId(task.jobTaskId)) + '</td>'
                + '<td>' + statusBadge(task.status) + '</td>'
                + '<td>' + esc(task.state || '—') + '</td>'
                + '<td class="mono">' + esc(formatTime(task.signalDate)) + '</td>'
                + '<td class="mono">' + esc(formatTime(task.startDate)) + '</td>'
                + '<td class="mono">' + esc(formatTime(task.endDate)) + '</td>'
                + '<td class="mono">' + esc(formatDuration(task.totalDuration || task.executionDuration)) + '</td>'
                + '</tr>';
        });
        if (html === lastTasksHtml) {
            return;
        }
        lastTasksHtml = html;
        elements.taskRows.innerHTML = html;
    }

    function renderJournal() {
        var task = findSelectedTask();
        if (!task) {
            elements.journalSection.classList.add('hidden');
            return;
        }

        elements.journalSection.classList.remove('hidden');

        if (!task.journal || task.journal.length === 0) {
            elements.journalEmpty.classList.remove('hidden');
            elements.journalTable.classList.add('hidden');
            return;
        }

        elements.journalEmpty.classList.add('hidden');
        elements.journalTable.classList.remove('hidden');

        var html = '';
        task.journal.forEach(function (entry) {
            html += '<tr>'
                + '<td class="mono">' + esc(formatTime(entry.timestamp)) + '</td>'
                + '<td class="level level-' + esc(String(entry.level || '').toLowerCase()) + '">' + esc(entry.level) + '</td>'
                + '<td>' + esc(entry.message) + '</td>'
                + '</tr>';
        });
        if (html === lastJournalHtml) {
            return;
        }
        lastJournalHtml = html;
        elements.journalRows.innerHTML = html;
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
            renderJournal();
            renderStatusBar();
        }).catch(showError);

        renderHealth();
    }

    elements.jobList.addEventListener('click', function (event) {
        var item = event.target.closest('.job-item');
        if (!item) {
            return;
        }
        var jobId = item.getAttribute('data-job-id');
        state.selectedJobId = state.selectedJobId === jobId ? null : jobId;
        state.selectedTaskId = null;
        refresh();
    });

    elements.taskRows.addEventListener('click', function (event) {
        var row = event.target.closest('.task-row');
        if (!row) {
            return;
        }
        var taskId = row.getAttribute('data-task-id');
        state.selectedTaskId = state.selectedTaskId === taskId ? null : taskId;
        renderTasks();
        renderJournal();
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
                renderJournal();
            }
        });
        eventSource.onopen = function () {
            setConnectionState('live');
        };
        eventSource.onerror = function () {
            setConnectionState('reconnecting');
        };
    }

    refresh();
    connectEvents();
})();
