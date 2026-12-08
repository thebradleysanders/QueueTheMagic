<script setup>
    import { BarElement, CategoryScale, Chart as ChartJS, Filler, Legend, LineElement, LinearScale, PointElement, Title, Tooltip } from 'chart.js';
    import { Bar, Line } from 'vue-chartjs';
    import { useRouter } from 'vue-router';

    import { computed, onMounted, onUnmounted, ref, watch } from 'vue';

    import AdminSubNav from '@/components/AdminSubNav.vue';
    import AdminConfig from '@/components/admin/config/AdminConfig.vue';

    import { moveItem, useDragReorder } from '@/composables/useDragReorder';

    import { useAdminStore } from '@/stores/admin';
    import { useShowStore } from '@/stores/show';

    ChartJS.register(CategoryScale, LinearScale, PointElement, LineElement, BarElement, Title, Tooltip, Legend, Filler);

    const router = useRouter();
    const admin = useAdminStore();
    const showStore = useShowStore();
    const activeTab = ref('queue');
    const cfgTab = ref('schedule');
    const repTab = ref('money');
    const audienceRange = ref(30); // days of the per-day table; 0 = everything stored
    const audienceTotals = computed(() => admin.audienceDays.reduce((t, d) => ({
        visits: t.visits + d.visits, listens: t.listens + d.listens, cheers: t.cheers + d.cheers
    }), { visits: 0, listens: 0, cheers: 0 }));
    const repSections = [
        { key: 'money', label: 'Money', hint: 'Donations and supporters' },
        { key: 'audience', label: 'Audience', hint: 'Visits and Listen live' },
        { key: 'songs', label: 'Songs', hint: 'Played, queued, ratings' }
    ];
    const mainTabs = [
        { key: 'queue', label: 'Queue', icon: 'list-ol' },
        { key: 'reports', label: 'Reports', icon: 'chart-bar' },
        { key: 'playlists', label: 'Playlists', icon: 'music' },
        { key: 'config', label: 'Config', icon: 'cog' }
    ];

    // Unsaved-changes tracking (the show override saves on its own, so it is ignored here)
    const snap = c => JSON.stringify({ ...c, showMode: undefined });
    const savedSnap = ref('');
    const savedCfg = ref(null); // last saved settings, for the per-section "unsaved" dots
    const cfgVersion = ref(0); // bumps when the working copy is replaced, so the sections start fresh
    function loadWorkingCopy() {
        editConfig.value = JSON.parse(JSON.stringify(admin.config));
        savedCfg.value = JSON.parse(JSON.stringify(admin.config));
        savedSnap.value = snap(editConfig.value);
        cfgVersion.value++;
    }
    async function reloadConfig() {
        await admin.fetchConfig();
        loadWorkingCopy();
    }
    const dirty = computed(() => !!editConfig.value && snap(editConfig.value) !== savedSnap.value);
    function discardChanges() {
        const mode = editConfig.value.showMode; // the override isn't part of Save
        loadWorkingCopy();
        editConfig.value.showMode = mode;
    }
    function warnIfDirty(e) {
        if (dirty.value) {
            e.preventDefault();
            e.returnValue = '';
        }
    }
    onMounted(() => window.addEventListener('beforeunload', warnIfDirty));
    onUnmounted(() => window.removeEventListener('beforeunload', warnIfDirty));
    const saving = ref(false);
    const saveMsg = ref(null);
    const editConfig = ref(null);
    const diagInterval = ref(null);
    const playlistEdits = ref({}); // id → {name, isEnabled}
    const playlistSaving = ref({});
    const expandedPlaylists = ref({}); // id → bool
    const playlistSongs = ref({}); // id → SongAdminDto[]
    const songEdits = ref({}); // songId → {title, artist}
    const songSaving = ref({}); // songId → bool

    onMounted(async () => {
        await Promise.all([admin.fetchReports(), admin.fetchSupporters(), admin.fetchRequestHistory(), admin.fetchAudienceDays(audienceRange.value), admin.fetchGuests(), admin.fetchRatings(), admin.fetchConfig(), admin.fetchDiagnostics(), admin.fetchPlaylists(), admin.fetchFppSequences(), admin.fetchFppPlaylists()]);
        loadWorkingCopy();
        diagInterval.value = setInterval(() => admin.fetchDiagnostics(), 5000);
    });

    function starsDisplay(avg) {
        const full = Math.floor(avg);
        const half = avg - full >= 0.5;
        return { full, half, empty: 5 - full - (half ? 1 : 0) };
    }

    function beforeUnmount() {
        clearInterval(diagInterval.value);
    }

    function logout() {
        admin.logout();
        router.push('/admin/login');
    }

    async function saveConfig() {
        saving.value = true;
        saveMsg.value = null;
        try {
            // Empty number boxes come through as '' but the server wants null
            for (const k of ['latitude', 'longitude']) if (editConfig.value[k] === '') editConfig.value[k] = null;
            const mode = editConfig.value.showMode;
            await admin.saveConfig(editConfig.value);
            // Start again from what the server stored (it tidies a few things, like old special dates)
            loadWorkingCopy();
            editConfig.value.showMode = mode;
            saveMsg.value = 'Saved';
            setTimeout(() => (saveMsg.value = null), 2000);
        } catch (e) {
            saveMsg.value = e.response?.data?.error || 'Save failed. Check your connection and try again.';
        } finally {
            saving.value = false;
        }
    }

    const modeOptions = [
        { value: 'auto', label: 'Automatic' },
        { value: 'on', label: 'Force on' },
        { value: 'off', label: 'Force off' }
    ];
    const modeMsg = ref(null);
    async function chooseMode(mode) {
        try {
            editConfig.value.showMode = await admin.setShowMode(mode);
            modeMsg.value = 'Applied.';
        } catch {
            modeMsg.value = 'Could not change mode.';
        }
        setTimeout(() => (modeMsg.value = null), 2000);
    }
    const seasonLive = computed(() => {
        const c = editConfig.value;
        if (!c) return false;
        if (c.showMode === 'on') return true;
        if (c.showMode === 'off') return false;
        const d = new Date();
        const today = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
        return !(c.seasonStart && today < c.seasonStart) && !(c.seasonEnd && today > c.seasonEnd);
    });
    const modeHelp = computed(() => {
        const m = editConfig.value?.showMode;
        if (m === 'on') return 'Forced on: the show runs now, ignoring the season dates and weekly hours.';
        if (m === 'off') return 'Forced off: the show is closed regardless of dates or hours.';
        return 'Automatic: follows the season dates and weekly hours (Config, Schedule).';
    });

    function playlistEdit(p) {
        if (!playlistEdits.value[p.id]) playlistEdits.value[p.id] = { name: p.name, isEnabled: p.isEnabled };
        return playlistEdits.value[p.id];
    }

    async function savePlaylist(p) {
        playlistSaving.value[p.id] = true;
        const edit = playlistEdits.value[p.id] ?? { name: p.name, isEnabled: p.isEnabled };
        await admin.updatePlaylist(p.id, edit.name, edit.isEnabled);
        delete playlistEdits.value[p.id];
        playlistSaving.value[p.id] = false;
    }

    // Display order of playlists and songs
    const orderMsg = ref(null);
    async function movePlaylist(from, to) {
        const next = moveItem(admin.playlists, from, to);
        if (next === admin.playlists) return;
        admin.playlists = next;
        try {
            await admin.reorderPlaylists(next.map(p => p.id));
            orderMsg.value = 'Order saved.';
        } catch {
            orderMsg.value = 'Could not save the order.';
            await admin.fetchPlaylists();
        }
        setTimeout(() => (orderMsg.value = null), 2000);
    }
    async function moveSong(playlistId, from, to) {
        const list = playlistSongs.value[playlistId];
        const next = moveItem(list, from, to);
        if (next === list) return;
        playlistSongs.value[playlistId] = next;
        try {
            await admin.reorderSongs(playlistId, next.map(s => s.id));
            orderMsg.value = 'Order saved.';
        } catch {
            orderMsg.value = 'Could not save the order.';
            playlistSongs.value[playlistId] = await admin.fetchPlaylistSongs(playlistId);
        }
        setTimeout(() => (orderMsg.value = null), 2000);
    }
    const playlistDrag = useDragReorder(movePlaylist);
    const songDrags = {};
    const songDrag = id => (songDrags[id] ??= useDragReorder((from, to) => moveSong(id, from, to)));
    // Only the grip is draggable, so typing in the name boxes still works normally
    const gripActive = ref(null);

    async function togglePlaylistSongs(p) {
        if (expandedPlaylists.value[p.id]) {
            expandedPlaylists.value[p.id] = false;
            return;
        }
        expandedPlaylists.value[p.id] = true;
        if (!playlistSongs.value[p.id]) {
            playlistSongs.value[p.id] = await admin.fetchPlaylistSongs(p.id);
        }
    }

    function songEdit(song) {
        if (!songEdits.value[song.id]) songEdits.value[song.id] = { title: song.title, artist: song.artist };
        return songEdits.value[song.id];
    }

    async function saveSong(playlistId, song) {
        songSaving.value[song.id] = true;
        const edit = songEdits.value[song.id] ?? { title: song.title, artist: song.artist };
        const updated = await admin.updateSong(song.id, edit.title, edit.artist);
        const list = playlistSongs.value[playlistId];
        if (list) {
            const idx = list.findIndex(s => s.id === song.id);
            if (idx !== -1) list[idx] = { ...list[idx], title: updated.title, artist: updated.artist };
        }
        delete songEdits.value[song.id];
        songSaving.value[song.id] = false;
    }

    // Delete asks once inline (click the bin, then "Delete") instead of a browser dialog.
    const songConfirm = ref(null); // songId waiting for the second click
    const songError = ref({}); // songId → message
    async function deleteSong(p, song) {
        if (songConfirm.value !== song.id) {
            songConfirm.value = song.id;
            setTimeout(() => songConfirm.value === song.id && (songConfirm.value = null), 4000);
            return;
        }
        songConfirm.value = null;
        songSaving.value[song.id] = true;
        try {
            await admin.deleteSong(song.id);
            playlistSongs.value[p.id] = playlistSongs.value[p.id].filter(s => s.id !== song.id);
            p.songCount = Math.max(0, (p.songCount ?? 1) - 1);
            delete songEdits.value[song.id];
        } catch (e) {
            songError.value[song.id] = e.response?.data?.error || 'Delete failed.';
            setTimeout(() => delete songError.value[song.id], 6000);
        }
        songSaving.value[song.id] = false;
    }

    // An FPP import (from Config) can move or remove songs: refresh any open song lists.
    watch(
        () => admin.playlists,
        async () => {
            for (const id of Object.keys(playlistSongs.value)) {
                if (expandedPlaylists.value[id] && admin.playlists.some(p => p.id === +id)) playlistSongs.value[id] = await admin.fetchPlaylistSongs(+id);
                else delete playlistSongs.value[id];
            }
        }
    );

    async function skipItem(id) {
        await admin.skipQueueItem(id);
        await showStore.fetchQueue();
    }

    // Chart data
    const donationChartData = computed(() => ({
        labels: admin.reports?.dailyStats.map(d => d.date.slice(5)) ?? [],
        datasets: [
            {
                label: 'Donations ($)',
                data: admin.reports?.dailyStats.map(d => Number(d.donations)) ?? [],
                borderColor: '#22c55e',
                backgroundColor: 'rgba(34,197,94,0.1)',
                fill: true,
                tension: 0.3
            }
        ]
    }));

    const queueChartData = computed(() => ({
        labels: admin.reports?.dailyStats.map(d => d.date.slice(5)) ?? [],
        datasets: [
            {
                label: 'Songs Queued',
                data: admin.reports?.dailyStats.map(d => d.songsQueued) ?? [],
                backgroundColor: 'rgba(99,102,241,0.7)',
                borderRadius: 4
            }
        ]
    }));

    const visitsChartData = computed(() => ({
        labels: admin.reports?.dailyStats.map(d => d.date.slice(5)) ?? [],
        datasets: [
            {
                type: 'bar',
                label: 'Visits',
                data: admin.reports?.dailyStats.map(d => d.visits) ?? [],
                backgroundColor: 'rgba(56,189,248,0.6)',
                borderRadius: 4
            },
            {
                type: 'line',
                label: 'Unique devices',
                data: admin.reports?.dailyStats.map(d => d.devices) ?? [],
                borderColor: '#f472b6',
                backgroundColor: 'rgba(244,114,182,0.1)',
                tension: 0.3
            },
            {
                type: 'line',
                label: 'Listen taps',
                data: admin.reports?.dailyStats.map(d => d.listens) ?? [],
                borderColor: '#4ade80',
                backgroundColor: 'rgba(74,222,128,0.1)',
                tension: 0.3
            },
            {
                type: 'line',
                label: 'Cheers',
                data: admin.reports?.dailyStats.map(d => d.cheers) ?? [],
                borderColor: '#fbbf24',
                backgroundColor: 'rgba(251,191,36,0.1)',
                tension: 0.3
            }
        ]
    }));

    function fmtDuration(secs) {
        if (!secs) return '0m';
        const h = Math.floor(secs / 3600);
        const m = Math.floor((secs % 3600) / 60);
        return h > 0 ? `${h}h ${m}m` : m > 0 ? `${m}m` : `${secs}s`;
    }
    // Of the devices that visited, how many tapped Listen
    const listenRate = computed(() => {
        const r = admin.reports;
        return r && r.uniqueDevices > 0 ? Math.round((r.listen.devices / r.uniqueDevices) * 100) : 0;
    });

    const chartOptions = {
        responsive: true,
        maintainAspectRatio: false,
        plugins: { legend: { display: false } },
        scales: {
            x: { ticks: { color: '#6b7280', maxTicksLimit: 10 }, grid: { color: '#1f2937' } },
            y: { ticks: { color: '#6b7280' }, grid: { color: '#1f2937' } }
        }
    };

</script>

<template>
    <main class="mx-auto max-w-6xl px-4 py-6 md:py-8">
        <div class="mb-5 flex items-center justify-between">
            <h1 class="text-2xl font-bold">Admin</h1>
            <button @click="logout" class="text-sm font-bold text-red-500 hover:text-white">Logout</button>
        </div>

        <!-- Always visible: is the show open, and the manual override -->
        <div
            v-if="editConfig"
            class="mb-5 flex flex-wrap items-center gap-x-4 gap-y-3 rounded-xl border p-3"
            :class="editConfig.showMode === 'auto' ? 'border-gray-800 bg-gray-900' : 'border-yellow-500/50 bg-yellow-500/10'"
        >
            <span class="rounded-full px-2.5 py-0.5 text-xs font-semibold" :class="seasonLive ? 'bg-green-500/15 text-green-300' : 'bg-red-500/15 text-red-300'">
                {{ seasonLive ? 'Live to visitors' : 'Closed to visitors' }}
            </span>
            <p class="min-w-48 flex-1 text-xs" :class="editConfig.showMode === 'auto' ? 'text-gray-400' : 'text-yellow-100'">
                <strong v-if="editConfig.showMode !== 'auto'">Manual override. </strong>{{ modeHelp }}
            </p>
            <span v-if="modeMsg" class="text-xs text-blue-400">{{ modeMsg }}</span>
            <span v-if="admin.diagnostics" class="hidden text-xs text-gray-500 sm:inline">
                Player:
                <span class="font-mono text-gray-300">{{ admin.diagnostics.state }}</span>
            </span>
            <div class="inline-flex overflow-hidden rounded-lg border border-gray-700" role="group" aria-label="Manual override">
                <button
                    v-for="m in modeOptions"
                    :key="m.value"
                    type="button"
                    @click="chooseMode(m.value)"
                    class="px-3 py-1.5 text-sm font-medium transition"
                    :class="editConfig.showMode === m.value ? 'bg-gray-100 text-gray-900' : 'bg-gray-800 text-gray-300 hover:bg-gray-700'"
                >
                    {{ m.label }}
                </button>
            </div>
        </div>

        <!-- Tabs -->
        <div class="mb-6 flex gap-1 rounded-xl border border-gray-800 bg-gray-900 p-1">
            <button
                v-for="tab in mainTabs"
                :key="tab.key"
                @click="activeTab = tab.key"
                class="min-w-0 flex-1 rounded-lg py-2 text-sm transition"
                :class="activeTab === tab.key ? 'bg-gray-700 font-medium text-white' : 'text-gray-400 hover:text-white'"
            >
                <font-awesome-icon :icon="['fas', tab.icon]" class="mr-1 text-gray-300" />
                {{ tab.label }}
                <span v-if="tab.key === 'config' && dirty" class="ml-1 inline-block size-2 rounded-full bg-yellow-400" title="Unsaved changes" />
            </button>
        </div>

        <!-- Reports Tab -->
        <div v-if="activeTab === 'reports'" class="md:grid md:grid-cols-[12.5rem_minmax(0,1fr)] md:gap-6">
            <AdminSubNav v-model="repTab" :items="repSections" />
            <div class="min-w-0">
                <!-- Money -->
                <div v-show="repTab === 'money'" class="flex flex-col gap-6">
                    <div v-if="admin.reports" class="grid grid-cols-2 gap-4">
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                    <p class="mb-1 text-xs text-gray-400">Total Donations</p>
                    <p class="text-2xl font-bold text-green-400">${{ Number(admin.reports.totalDonations).toFixed(2) }}</p>
                </div>
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                    <p class="mb-1 text-xs text-gray-400">Highest Donation</p>
                    <p class="text-2xl font-bold text-yellow-400">${{ Number(admin.reports.highestDonation).toFixed(2) }}</p>
                </div>
                    </div>
                    <div v-if="admin.reports" class="grid gap-6">
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-5">
                    <p class="mb-4 text-sm text-gray-400">Daily Donations (30d)</p>
                    <div class="h-48">
                        <Line :data="donationChartData" :options="chartOptions" />
                    </div>
                </div>
                    </div>
                    <div class="rounded-xl border border-gray-800 bg-gray-900 p-5">
                                <div class="mb-3 flex items-center justify-between gap-3">
                                    <h3 class="text-sm font-semibold tracking-wide text-gray-300 uppercase">Supporters list</h3>
                                    <span class="text-xs" :class="editConfig?.showSupporters ? 'text-green-400' : 'text-gray-500'">{{ editConfig?.showSupporters ? 'Public' : 'Hidden (turn on in Config → Requests & money)' }}</span>
                                </div>
                                <p class="mb-3 text-xs text-gray-500">Latest 200 payments. Hiding a name makes that entry Anonymous; the payment itself is kept.</p>
                                <div v-if="!admin.supporters.length" class="py-6 text-center text-sm text-gray-500">No payments yet.</div>
                                <div v-else class="max-h-96 divide-y divide-gray-800 overflow-y-auto">
                                    <div v-for="s in admin.supporters" :key="s.id" class="flex items-center gap-3 py-2 text-sm">
                                        <span class="min-w-0 flex-1 truncate" :class="s.name ? 'text-gray-100' : 'text-gray-500 italic'">{{ s.name || 'Anonymous' }}</span>
                                        <span class="w-16 shrink-0 text-xs text-gray-500 capitalize">{{ s.kind }}</span>
                                        <span class="w-16 shrink-0 text-right text-gray-300 tabular-nums">${{ Number(s.amount).toFixed(2) }}</span>
                                        <span class="hidden w-28 shrink-0 text-right text-xs text-gray-500 sm:block">{{ new Date(s.at).toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' }) }}</span>
                                        <button v-if="s.name" @click="admin.hideSupporterName(s.id)" class="shrink-0 rounded-md border border-gray-700 px-2 py-1 text-xs text-gray-300 hover:border-red-500/50 hover:text-red-300">Hide name</button>
                                        <span v-else class="w-[70px] shrink-0" />
                                    </div>
                                </div>
                            </div>
                </div>

                <!-- Audience -->
                <div v-show="repTab === 'audience'" class="flex flex-col gap-6">
                    <div v-if="admin.reports" class="grid grid-cols-3 gap-4">
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                    <p class="mb-1 text-xs text-gray-400">Visits Today</p>
                    <p class="text-2xl font-bold text-sky-400">{{ admin.reports.visitsToday }}</p>
                </div>
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                    <p class="mb-1 text-xs text-gray-400">Visits (30d)</p>
                    <p class="text-2xl font-bold text-white">{{ admin.reports.totalVisits }}</p>
                </div>
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                    <p class="mb-1 text-xs text-gray-400">Unique Devices (30d)</p>
                    <p class="text-2xl font-bold text-pink-400">{{ admin.reports.uniqueDevices }}</p>
                </div>
                    </div>
            <div v-if="admin.reports?.listen" class="">
                <div class="mb-2 flex items-center justify-between gap-3">
                    <h2 class="text-sm font-semibold tracking-wide text-gray-300 uppercase">Listen live (30d)</h2>
                    <span v-if="admin.reports.listen.listeningNow > 0" class="rounded-full bg-green-500/15 px-2.5 py-0.5 text-xs font-semibold text-green-300">{{ admin.reports.listen.listeningNow }} listening now</span>
                </div>
                <div class="grid grid-cols-2 gap-4 md:grid-cols-5">
                    <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                        <p class="mb-1 text-xs text-gray-400">Listen taps</p>
                        <p class="text-2xl font-bold text-green-400">{{ admin.reports.listen.sessions }}</p>
                        <p class="mt-0.5 text-xs text-gray-500">{{ admin.reports.listen.sessionsToday }} today</p>
                    </div>
                    <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                        <p class="mb-1 text-xs text-gray-400">Unique listeners</p>
                        <p class="text-2xl font-bold text-white">{{ admin.reports.listen.devices }}</p>
                        <p class="mt-0.5 text-xs text-gray-500">{{ listenRate }}% of visitors</p>
                    </div>
                    <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                        <p class="mb-1 text-xs text-gray-400">Avg. listen time</p>
                        <p class="text-2xl font-bold text-white">{{ fmtDuration(admin.reports.listen.averageSeconds) }}</p>
                    </div>
                    <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                        <p class="mb-1 text-xs text-gray-400">Total listening</p>
                        <p class="text-2xl font-bold text-white">{{ fmtDuration(admin.reports.listen.totalSeconds) }}</p>
                    </div>
                    <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                        <p class="mb-1 text-xs text-gray-400">Peak at once</p>
                        <p class="text-2xl font-bold text-yellow-400">{{ admin.reports.listen.peakConcurrent }}</p>
                    </div>
                </div>
            </div>

                    <div v-if="admin.reports">
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-5">
                    <p class="mb-4 text-sm text-gray-400">Visits, Unique Devices, Listen taps &amp; Cheers (30d)</p>
                    <div class="h-48">
                        <Bar :data="visitsChartData" :options="chartOptions" />
                    </div>
                </div>
                    </div>
                    <div class="rounded-xl border border-gray-800 bg-gray-900 p-5">
                        <div class="mb-3 flex items-center justify-between gap-3">
                            <h3 class="text-sm font-semibold tracking-wide text-gray-300 uppercase">Per day</h3>
                            <select v-model.number="audienceRange" @change="admin.fetchAudienceDays(audienceRange)" class="rounded-lg border border-gray-700 bg-gray-800 px-2 py-1 text-xs text-gray-200">
                                <option :value="7">Last 7 days</option>
                                <option :value="30">Last 30 days</option>
                                <option :value="90">Last 90 days</option>
                                <option :value="365">Last year</option>
                                <option :value="0">Everything</option>
                            </select>
                        </div>
                        <p class="mb-3 text-xs text-gray-500">Days are counted in UTC. Everything is kept until you clear stats for a new season.</p>
                        <div v-if="!admin.audienceDays.length" class="py-6 text-center text-sm text-gray-500">Nothing recorded in this range.</div>
                        <div v-else class="max-h-96 overflow-y-auto">
                            <div class="sticky top-0 flex items-center gap-3 bg-gray-900 pb-2 text-xs text-gray-500">
                                <span class="min-w-0 flex-1">Day</span>
                                <span class="w-14 text-right">Visits</span>
                                <span class="w-14 text-right">Devices</span>
                                <span class="w-14 text-right">Listens</span>
                                <span class="w-14 text-right">Cheers</span>
                            </div>
                            <div class="divide-y divide-gray-800">
                                <div v-for="d in admin.audienceDays" :key="d.date" class="flex items-center gap-3 py-2 text-sm tabular-nums">
                                    <span class="min-w-0 flex-1 text-gray-300">{{ new Date(d.date + 'T00:00:00').toLocaleDateString(undefined, { weekday: 'short', month: 'short', day: 'numeric', year: 'numeric' }) }}</span>
                                    <span class="w-14 text-right text-gray-100">{{ d.visits }}</span>
                                    <span class="w-14 text-right text-gray-400">{{ d.devices }}</span>
                                    <span class="w-14 text-right text-gray-100">{{ d.listens }}</span>
                                    <span class="w-14 text-right text-yellow-400">{{ d.cheers }}</span>
                                </div>
                            </div>
                            <div class="mt-1 flex items-center gap-3 border-t border-gray-700 pt-2 text-sm font-semibold tabular-nums">
                                <span class="min-w-0 flex-1 text-gray-300">Total</span>
                                <span class="w-14 text-right text-white">{{ audienceTotals.visits }}</span>
                                <span class="w-14" />
                                <span class="w-14 text-right text-white">{{ audienceTotals.listens }}</span>
                                <span class="w-14 text-right text-yellow-400">{{ audienceTotals.cheers }}</span>
                            </div>
                        </div>
                    </div>
                </div>

                <!-- Songs -->
                <div v-show="repTab === 'songs'" class="flex flex-col gap-6">
                    <div v-if="admin.reports" class="grid grid-cols-2 gap-4">
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                    <p class="mb-1 text-xs text-gray-400">Songs Played</p>
                    <p class="text-2xl font-bold text-white">{{ admin.reports.totalSongsPlayed }}</p>
                </div>
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-4">
                    <p class="mb-1 text-xs text-gray-400">Top Song</p>
                    <p class="truncate text-sm font-bold text-white">{{ admin.reports.topSong || '-' }}</p>
                </div>
                    </div>
                    <div v-if="admin.reports">
                <div class="rounded-xl border border-gray-800 bg-gray-900 p-5">
                    <p class="mb-4 text-sm text-gray-400">Songs Queued (30d)</p>
                    <div class="h-48">
                        <Bar :data="queueChartData" :options="chartOptions" />
                    </div>
                </div>
                    </div>
                    <div class="rounded-xl border border-gray-800 bg-gray-900 p-5">
                        <div class="mb-3 flex items-center justify-between gap-3">
                            <h3 class="text-sm font-semibold tracking-wide text-gray-300 uppercase">Request history</h3>
                            <button @click="admin.fetchRequestHistory()" class="rounded-lg bg-gray-800 px-3 py-1.5 text-xs text-gray-300 hover:bg-gray-700">Refresh</button>
                        </div>
                        <p class="mb-3 text-xs text-gray-500">Latest 200 requested songs, newest first.</p>
                        <div v-if="!admin.requestHistory.length" class="py-6 text-center text-sm text-gray-500">No requests yet.</div>
                        <div v-else class="max-h-96 divide-y divide-gray-800 overflow-y-auto">
                            <div v-for="r in admin.requestHistory" :key="r.id" class="flex items-center gap-3 py-2 text-sm">
                                <span class="min-w-0 flex-1 truncate text-gray-100">{{ r.title }}<span v-if="r.artist" class="text-gray-500"> · {{ r.artist }}</span></span>
                                <span class="hidden w-20 shrink-0 text-xs text-gray-500 sm:block">{{ r.isGuest ? 'Guest pass' : r.paid ? 'Paid' : 'Free' }}</span>
                                <span class="w-16 shrink-0 text-xs text-gray-400">{{ r.status }}</span>
                                <span class="w-28 shrink-0 text-right text-xs text-gray-500">{{ new Date(r.at).toLocaleString(undefined, { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' }) }}</span>
                            </div>
                        </div>
                    </div>
                    <div>
                    <!-- Song Ratings section -->
                    <div class="mb-4 flex items-center justify-between">
                        <h2 class="text-sm font-semibold tracking-wide text-gray-300 uppercase">⭐ Song Ratings</h2>
                        <button @click="admin.fetchRatings()" class="rounded-lg bg-gray-800 px-3 py-1.5 text-xs text-gray-300 hover:bg-gray-700">Refresh</button>
                    </div>

                    <div v-if="admin.ratings.length === 0" class="rounded-xl border border-gray-800 bg-gray-900 py-10 text-center text-sm text-gray-400">No ratings yet, guests can rate songs while they play.</div>

                    <div v-else>
                        <!-- Rating stat cards -->
                        <div class="mb-4 grid grid-cols-3 gap-4">
                            <div class="rounded-xl border border-gray-800 bg-gray-900 p-4 text-center">
                                <p class="mb-1 text-xs text-gray-500">Songs Rated</p>
                                <p class="text-2xl font-bold text-white">{{ admin.ratings.length }}</p>
                            </div>
                            <div class="rounded-xl border border-gray-800 bg-gray-900 p-4 text-center">
                                <p class="mb-1 text-xs text-gray-500">Total Votes</p>
                                <p class="text-2xl font-bold text-yellow-400">{{ admin.ratings.reduce((s, r) => s + r.totalRatings, 0) }}</p>
                            </div>
                            <div class="rounded-xl border border-gray-800 bg-gray-900 p-4 text-center">
                                <p class="mb-1 text-xs text-gray-500">Overall Avg</p>
                                <p class="text-2xl font-bold text-green-400">
                                    {{ (admin.ratings.reduce((s, r) => s + r.averageRating * r.totalRatings, 0) / admin.ratings.reduce((s, r) => s + r.totalRatings, 0)).toFixed(1) }}
                                </p>
                            </div>
                        </div>

                        <!-- Ratings table -->
                        <div class="overflow-hidden rounded-xl border border-gray-800 bg-gray-900">
                            <div class="grid grid-cols-12 border-b border-gray-800 bg-gray-950 px-4 py-2.5 text-xs tracking-wide text-gray-500 uppercase">
                                <span class="col-span-5">Song</span>
                                <span class="col-span-3">Rating</span>
                                <span class="col-span-2 text-center">Votes</span>
                                <span class="col-span-2 text-right">Breakdown</span>
                            </div>
                            <div v-for="(r, i) in admin.ratings" :key="r.songId" class="grid grid-cols-12 items-center border-b border-gray-800/50 px-4 py-3 last:border-0" :class="i % 2 === 0 ? '' : 'bg-gray-900/50'">
                                <div class="col-span-5 min-w-0 pr-2">
                                    <p class="truncate text-sm font-medium text-white">{{ r.title }}</p>
                                    <p class="truncate text-xs text-gray-500">{{ r.artist || r.playlistName }}</p>
                                </div>
                                <div class="col-span-3 flex items-center gap-1.5">
                                    <span class="text-base leading-none text-yellow-400">
                                        <span v-for="n in starsDisplay(r.averageRating).full" :key="'f' + n">★</span>
                                        <span v-if="starsDisplay(r.averageRating).half">½</span>
                                        <span v-for="n in starsDisplay(r.averageRating).empty" :key="'e' + n" class="opacity-25">★</span>
                                    </span>
                                    <span class="text-sm font-bold text-white">{{ r.averageRating }}</span>
                                </div>
                                <div class="col-span-2 text-center">
                                    <span class="text-sm text-gray-400">{{ r.totalRatings }}</span>
                                </div>
                                <div class="col-span-2 flex flex-col items-end gap-0.5">
                                    <div v-for="(count, si) in [r.fiveStars, r.fourStars, r.threeStars, r.twoStars, r.oneStar]" :key="si" class="flex w-full items-center justify-end gap-1">
                                        <div class="h-1.5 rounded-full bg-yellow-500/60" :style="`width: ${r.totalRatings > 0 ? (count / r.totalRatings) * 48 : 0}px`" />
                                    </div>
                                </div>
                            </div>
                        </div>
                    </div>
                    </div>
                </div>
            </div>
        </div>

        <div v-if="activeTab === 'playlists'">
            <div v-if="admin.playlists.length === 0" class="rounded-xl border border-gray-800 bg-gray-900 py-10 text-center">
                <p class="mb-1 font-medium text-gray-400">No playlists imported yet</p>
                <p class="text-sm text-gray-600">
                    Go to Config → Falcon Player and click
                    <strong class="text-gray-400">Import Playlists</strong>
                    to pull in playlists from your Falcon Player instance.
                </p>
            </div>

            <p v-if="admin.playlists.length > 1" class="mb-3 flex items-center justify-between text-xs text-gray-500">
                <span>Use the arrows (or drag the grip) to change the order visitors see. Changes save automatically.</span>
                <span v-if="orderMsg" class="text-blue-400">{{ orderMsg }}</span>
            </p>

            <div class="space-y-3">
                <div
                    v-for="(p, pi) in admin.playlists"
                    :key="p.id"
                    :draggable="gripActive === 'p' + p.id"
                    @dragstart="playlistDrag.start(pi, $event)"
                    @dragover="playlistDrag.over(pi, $event)"
                    @drop="playlistDrag.drop(pi, $event)"
                    @dragend="playlistDrag.end(); gripActive = null"
                    class="rounded-xl border bg-gray-900 transition"
                    :class="playlistDrag.dragOver.value === pi && playlistDrag.dragFrom.value !== pi ? 'border-green-500' : 'border-gray-800'"
                >
                    <!-- Playlist header row -->
                    <div class="flex flex-col gap-3 p-4 md:flex-row md:items-start">
                        <div class="flex shrink-0 items-center gap-0.5 md:pt-0.5">
                            <button type="button" @click="movePlaylist(pi, pi - 1)" :disabled="pi === 0" aria-label="Move playlist up" class="rounded p-1.5 text-gray-400 hover:bg-gray-800 hover:text-white disabled:opacity-25">
                                <font-awesome-icon :icon="['fas', 'chevron-up']" />
                            </button>
                            <span @mousedown="gripActive = 'p' + p.id" @mouseup="gripActive = null" title="Drag to reorder" class="hidden cursor-grab px-1.5 py-0.5 text-gray-600 hover:text-gray-300 md:block">
                                <font-awesome-icon :icon="['fas', 'grip-vertical']" />
                            </span>
                            <button type="button" @click="movePlaylist(pi, pi + 1)" :disabled="pi === admin.playlists.length - 1" aria-label="Move playlist down" class="rounded p-1.5 text-gray-400 hover:bg-gray-800 hover:text-white disabled:opacity-25">
                                <font-awesome-icon :icon="['fas', 'chevron-down']" />
                            </button>
                        </div>
                        <div class="min-w-0 flex-1">
                            <input
                                :value="(playlistEdits[p.id] ?? p).name"
                                @input="
                                    e => {
                                        playlistEdit(p).name = e.target.value;
                                    }
                                "
                                class="input w-full"
                            />
                            <p class="mt-1 truncate text-xs text-gray-400">FPP: {{ p.fppPlaylistName }} · {{ p.songCount }} songs</p>
                        </div>
                        <div class="flex shrink-0 items-center gap-4">
                            <label class="flex cursor-pointer items-center gap-2 text-sm text-gray-300">
                                <input
                                    type="checkbox"
                                    :checked="(playlistEdits[p.id] ?? p).isEnabled"
                                    @change="
                                        e => {
                                            playlistEdit(p).isEnabled = e.target.checked;
                                        }
                                    "
                                    class="accent-green-500"
                                />
                                Visible to users
                            </label>
                            <button @click="savePlaylist(p)" :disabled="playlistSaving[p.id]" class="rounded-lg bg-green-600 px-3 py-1.5 text-sm text-white hover:bg-green-500 disabled:opacity-40">
                                {{ playlistSaving[p.id] ? '...' : 'Save' }}
                            </button>
                            <button @click="togglePlaylistSongs(p)" class="rounded-lg bg-gray-700 px-3 py-1.5 text-sm text-gray-300 hover:bg-gray-600">
                                {{ expandedPlaylists[p.id] ? 'Hide Songs' : 'Edit Songs' }}
                            </button>
                        </div>
                    </div>

                    <!-- Song list (expandable) -->
                    <div v-if="expandedPlaylists[p.id]" class="border-t border-gray-800 px-4 pb-4 pt-3">
                        <p v-if="!playlistSongs[p.id]" class="text-sm text-gray-500">Loading...</p>
                        <p v-else-if="playlistSongs[p.id].length === 0" class="text-sm text-gray-500">No songs in this playlist.</p>
                        <div v-else class="space-y-2">
                            <div
                                v-for="(song, si) in playlistSongs[p.id]"
                                :key="song.id"
                                :draggable="gripActive === 's' + song.id"
                                @dragstart.stop="songDrag(p.id).start(si, $event)"
                                @dragover.stop="songDrag(p.id).over(si, $event)"
                                @drop.stop="songDrag(p.id).drop(si, $event)"
                                @dragend.stop="songDrag(p.id).end(); gripActive = null"
                                class="flex flex-col gap-2 rounded-lg border bg-gray-800 px-3 py-2 md:flex-row md:items-center"
                                :class="songDrag(p.id).dragOver.value === si && songDrag(p.id).dragFrom.value !== si ? 'border-green-500' : 'border-gray-700'"
                            >
                                <div class="flex shrink-0 items-center gap-0.5">
                                    <button type="button" @click="moveSong(p.id, si, si - 1)" :disabled="si === 0" aria-label="Move song up" class="rounded p-1.5 text-gray-400 hover:bg-gray-700 hover:text-white disabled:opacity-25">
                                        <font-awesome-icon :icon="['fas', 'chevron-up']" />
                                    </button>
                                    <button type="button" @click="moveSong(p.id, si, si + 1)" :disabled="si === playlistSongs[p.id].length - 1" aria-label="Move song down" class="rounded p-1.5 text-gray-400 hover:bg-gray-700 hover:text-white disabled:opacity-25">
                                        <font-awesome-icon :icon="['fas', 'chevron-down']" />
                                    </button>
                                    <span @mousedown="gripActive = 's' + song.id" @mouseup="gripActive = null" title="Drag to reorder" class="hidden cursor-grab px-1.5 text-gray-600 hover:text-gray-300 md:block">
                                        <font-awesome-icon :icon="['fas', 'grip-vertical']" />
                                    </span>
                                </div>
                                <div class="grid min-w-0 flex-1 grid-cols-1 gap-2 md:grid-cols-2">
                                    <input
                                        :value="(songEdits[song.id] ?? song).title"
                                        @input="e => { songEdit(song).title = e.target.value; }"
                                        placeholder="Song title"
                                        class="input text-sm"
                                    />
                                    <input
                                        :value="(songEdits[song.id] ?? song).artist"
                                        @input="e => { songEdit(song).artist = e.target.value; }"
                                        placeholder="Artist"
                                        class="input text-sm"
                                    />
                                </div>
                                <div class="flex shrink-0 items-center gap-2">
                                    <span class="hidden text-xs text-gray-500 md:block">{{ song.filename }}</span>
                                    <button
                                        @click="saveSong(p.id, song)"
                                        :disabled="songSaving[song.id] || !songEdits[song.id]"
                                        class="rounded-lg bg-indigo-600 px-3 py-1.5 text-xs text-white hover:bg-indigo-500 disabled:opacity-40"
                                    >
                                        {{ songSaving[song.id] ? '...' : 'Save' }}
                                    </button>
                                    <button
                                        type="button"
                                        @click="deleteSong(p, song)"
                                        :disabled="songSaving[song.id]"
                                        :aria-label="songConfirm === song.id ? 'Confirm delete' : 'Delete song'"
                                        :title="songConfirm === song.id ? '' : 'Remove from QTM (not from FPP)'"
                                        class="rounded-lg px-2.5 py-1.5 text-xs disabled:opacity-40"
                                        :class="songConfirm === song.id ? 'bg-red-600 text-white hover:bg-red-500' : 'text-gray-400 hover:bg-red-500/15 hover:text-red-300'"
                                    >
                                        <template v-if="songConfirm === song.id">Delete</template>
                                        <font-awesome-icon v-else :icon="['fas', 'trash-can']" />
                                    </button>
                                </div>
                                <p v-if="songError[song.id]" class="text-xs text-red-300 md:basis-full">{{ songError[song.id] }}</p>
                            </div>
                        </div>
                    </div>
                </div>
            </div>
        </div>

        <!-- Config Tab -->
        <form v-if="activeTab === 'config' && editConfig" @submit.prevent="saveConfig">
            <AdminConfig :key="cfgVersion" :cfg="editConfig" :saved="savedCfg" v-model:section="cfgTab" @reload="reloadConfig" />

            <!-- Unsaved-changes bar -->
            <div v-if="dirty || saveMsg" class="fixed inset-x-0 bottom-0 z-30 border-t border-gray-800 bg-gray-900/95 px-4 py-3 backdrop-blur">
                <div class="mx-auto flex max-w-6xl items-center justify-between gap-4">
                    <p class="text-sm" :class="saveMsg && !dirty ? (saveMsg === 'Saved' ? 'text-green-400' : 'text-red-400') : 'text-yellow-300'">
                        {{ dirty ? (saveMsg && saveMsg !== 'Saved' ? saveMsg : 'Unsaved changes') : saveMsg }}
                    </p>
                    <div class="flex items-center gap-3">
                        <button v-if="dirty" type="button" @click="discardChanges" class="text-sm text-gray-400 hover:text-gray-200">Discard</button>
                        <button v-if="dirty" type="submit" :disabled="saving" class="rounded-xl bg-green-600 px-6 py-2 font-semibold text-white hover:bg-green-500 disabled:opacity-50">
                            {{ saving ? 'Saving...' : 'Save changes' }}
                        </button>
                    </div>
                </div>
            </div>
        </form>

        <!-- Queue Tab -->
        <div v-if="activeTab === 'queue'">
            <!-- Live queue -->
            <div class="rounded-xl border border-gray-800 bg-gray-900 p-5">
                <h3 class="mb-3 text-sm font-semibold tracking-wide text-gray-300 uppercase">Live Queue</h3>
                <div v-if="showStore.queue.length === 0" class="text-sm text-gray-500">Queue is empty.</div>
                <div v-else class="space-y-2">
                    <div v-for="item in showStore.queue" :key="item.id" class="flex items-center gap-3 rounded-lg bg-gray-950 px-4 py-2.5">
                        <span class="w-6 text-sm text-gray-600">{{ item.position }}</span>
                        <div class="min-w-0 flex-1">
                            <p class="text-sm font-medium text-white">{{ item.title }}</p>
                            <p class="text-xs text-gray-500">{{ item.artist }} · {{ item.status }}</p>
                        </div>
                        <button @click="skipItem(item.id)" class="rounded-lg bg-red-500/10 px-3 py-1 text-xs text-red-400 hover:text-red-300">Skip</button>
                    </div>
                </div>
            </div>

            <!-- Diagnostics -->
            <div class="mt-6 rounded-xl border border-gray-800 bg-gray-900 p-5" v-if="admin.diagnostics">
                <h3 class="mb-3 text-sm font-semibold tracking-wide text-gray-300 uppercase">Player diagnostics</h3>
                <div class="mb-4 flex gap-4">
                    <div>
                        <span class="text-xs text-gray-500">State</span>
                        <p class="font-mono font-bold text-green-400">{{ admin.diagnostics.state }}</p>
                    </div>
                    <div>
                        <span class="text-xs text-gray-500">Sync</span>
                        <p class="font-mono text-white">{{ admin.diagnostics.syncStatus }}</p>
                    </div>
                    <div>
                        <span class="text-xs text-gray-500">Active Item</span>
                        <p class="font-mono text-white">{{ admin.diagnostics.activeQueueItemId ?? '-' }}</p>
                    </div>
                </div>

                <div class="mt-4">
                    <p class="mb-2 text-xs text-gray-500">FPP Command Log (last 30)</p>
                    <div class="max-h-48 space-y-1 overflow-y-auto rounded-lg bg-gray-950 p-3 font-mono text-xs">
                        <div v-for="(cmd, i) in admin.diagnostics.commandLog.slice().reverse()" :key="i" class="flex gap-2 text-gray-400">
                            <span class="text-gray-600">{{ cmd.timestamp?.slice(11, 19) }}</span>
                            <span :class="cmd.statusCode === 200 ? 'text-green-400' : cmd.statusCode === 0 ? 'text-red-400' : 'text-yellow-400'">
                                {{ cmd.statusCode || 'ERR' }}
                            </span>
                            <span class="text-gray-500">{{ cmd.durationMs }}ms</span>
                            <span class="truncate">{{ cmd.url }}</span>
                        </div>
                        <p v-if="!admin.diagnostics.commandLog.length" class="text-gray-600">No commands yet.</p>
                    </div>
                </div>
            </div>
        </div>
    </main>
</template>

<style scoped>
    @reference "tailwindcss";
    .input {
        @apply w-full rounded-lg border border-gray-700 bg-gray-800 px-3 py-2 text-sm text-white focus:border-green-500 focus:outline-none;
    }
    /* segmented choice (Normal / Special / Off) */
    .seg {
        @apply inline-flex overflow-hidden rounded-lg border border-gray-700;
    }
    .seg button {
        @apply px-2.5 py-1 text-xs text-gray-400 hover:bg-gray-700;
    }
    .seg button + button {
        @apply border-l border-gray-700;
    }
    .seg button.on {
        @apply bg-gray-600 text-white;
    }
    /* compact inline control (sizes itself, unlike .input) */
    .field {
        @apply rounded-lg border border-gray-700 bg-gray-900 px-2.5 py-1.5 text-xs text-white focus:border-green-500 focus:outline-none;
    }
</style>
