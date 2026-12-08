import axios from 'axios';
import { defineStore } from 'pinia';

import { ref } from 'vue';

export const useAdminStore = defineStore('admin', () => {
    const token = ref(localStorage.getItem('adminToken') || null);
    const config = ref(null);
    const reports = ref(null);
    const diagnostics = ref(null);

    function setToken(t) {
        token.value = t;
        if (t) localStorage.setItem('adminToken', t);
        else localStorage.removeItem('adminToken');
    }

    function logout() {
        setToken(null);
    }

    function authHeaders() {
        return token.value ? { Authorization: `Bearer ${token.value}` } : {};
    }

    async function login(password) {
        const { data } = await axios.post('/api/admin/login', { password });
        setToken(data.token);
    }

    async function fetchConfig() {
        const { data } = await axios.get('/api/admin/config', { headers: authHeaders() });
        config.value = data;
    }

    async function saveConfig(updated) {
        const { data } = await axios.put('/api/admin/config', updated, { headers: authHeaders() });
        config.value = data;
    }

    /** Manual override: 'auto' | 'on' | 'off'. Applies immediately (no Save needed). */
    async function setShowMode(mode) {
        const { data } = await axios.put('/api/admin/show-mode', { mode }, { headers: authHeaders() });
        if (config.value) config.value.showMode = data.mode;
        return data.mode;
    }

    const supporters = ref([]);
    async function fetchSupporters() {
        const { data } = await axios.get('/api/admin/supporters', { headers: authHeaders() });
        supporters.value = data;
    }
    async function hideSupporterName(id) {
        await axios.put(`/api/admin/supporters/${id}/hide-name`, {}, { headers: authHeaders() });
        const row = supporters.value.find(s => s.id === id);
        if (row) row.name = null;
    }

    const audienceDays = ref([]);
    /** Per-day visits, listens and cheers. days = 0 for everything stored. */
    async function fetchAudienceDays(days = 0) {
        const { data } = await axios.get('/api/admin/audience-days', { params: { days }, headers: authHeaders() });
        audienceDays.value = data;
    }

    const requestHistory = ref([]);
    async function fetchRequestHistory() {
        const { data } = await axios.get('/api/admin/requests', { headers: authHeaders() });
        requestHistory.value = data;
    }

    async function fetchListenStatus() {
        const { data } = await axios.get('/api/admin/listen/status', { headers: authHeaders() });
        return data;
    }

    async function resetStats() {
        const { data } = await axios.post('/api/admin/stats/reset', {}, { headers: authHeaders() });
        await fetchReports();
        return data;
    }

    const guests = ref([]);
    async function fetchGuests() {
        const { data } = await axios.get('/api/admin/guests', { headers: authHeaders() });
        guests.value = data;
    }
    async function addGuest(name) {
        const { data } = await axios.post('/api/admin/guests', { name }, { headers: authHeaders() });
        guests.value = [...guests.value, data].sort((a, b) => a.name.localeCompare(b.name));
        return data;
    }
    async function deleteGuest(id) {
        await axios.delete(`/api/admin/guests/${id}`, { headers: authHeaders() });
        guests.value = guests.value.filter(g => g.id !== id);
    }

    async function fetchReports() {
        const { data } = await axios.get('/api/admin/reports', { headers: authHeaders() });
        reports.value = data;
    }

    async function fetchDiagnostics() {
        const { data } = await axios.get('/api/admin/diagnostics', { headers: authHeaders() });
        diagnostics.value = data;
    }

    /** Checks an FPP address without saving it. Returns { ok, status, version, playlists, sequences, error }. */
    async function testFpp(address) {
        const { data } = await axios.post('/api/admin/fpp/test', { address }, { headers: authHeaders() });
        return data;
    }

    async function testMqtt() {
        await axios.post('/api/admin/mqtt/test', {}, { headers: authHeaders() });
    }

    async function syncSongs() {
        const { data } = await axios.post('/api/admin/sync-songs', {}, { headers: authHeaders() });
        return data;
    }

    async function syncPlaylists() {
        const { data } = await axios.post('/api/admin/sync-playlists', {}, { headers: authHeaders() });
        return data;
    }

    const playlists = ref([]);
    const ratings = ref([]);

    const fppSequences = ref([]);
    async function fetchFppSequences() {
        try {
            const { data } = await axios.get('/api/admin/fpp/sequences', { headers: authHeaders() });
            fppSequences.value = data;
        } catch {
            fppSequences.value = [];
        }
    }

    // Every playlist on FPP (not just the imported ones), for picking idle looks
    const fppPlaylists = ref([]);
    async function fetchFppPlaylists() {
        try {
            const { data } = await axios.get('/api/admin/fpp/playlists', { headers: authHeaders() });
            fppPlaylists.value = data;
        } catch {
            fppPlaylists.value = [];
        }
    }

    async function fetchPlaylists() {
        const { data } = await axios.get('/api/admin/playlists', { headers: authHeaders() });
        playlists.value = data;
    }

    async function updatePlaylist(id, name, isEnabled) {
        const { data } = await axios.put(`/api/admin/playlists/${id}`, { name, isEnabled }, { headers: authHeaders() });
        const idx = playlists.value.findIndex(p => p.id === id);
        if (idx !== -1) playlists.value[idx] = { ...playlists.value[idx], name: data.name, isEnabled: data.isEnabled };
    }

    async function skipQueueItem(id) {
        await axios.post(`/api/admin/queue/${id}/skip`, {}, { headers: authHeaders() });
    }

    async function syncSchedule() {
        const { data } = await axios.post('/api/admin/sync-schedule', {}, { headers: authHeaders() });
        return data;
    }

    async function fetchRatings() {
        const { data } = await axios.get('/api/admin/ratings', { headers: authHeaders() });
        ratings.value = data;
    }

    async function fetchPlaylistSongs(playlistId) {
        const { data } = await axios.get(`/api/admin/playlists/${playlistId}/songs`, { headers: authHeaders() });
        return data;
    }

    async function reorderPlaylists(ids) {
        await axios.put('/api/admin/playlists/order', { ids }, { headers: authHeaders() });
    }

    async function reorderSongs(playlistId, ids) {
        await axios.put(`/api/admin/playlists/${playlistId}/songs/order`, { ids }, { headers: authHeaders() });
    }

    async function updateSong(id, title, artist) {
        const { data } = await axios.put(`/api/admin/songs/${id}`, { title, artist }, { headers: authHeaders() });
        return data;
    }

    async function deleteSong(id) {
        await axios.delete(`/api/admin/songs/${id}`, { headers: authHeaders() });
    }

    return {
        token,
        config,
        reports,
        diagnostics,
        playlists,
        ratings,
        requestHistory,
        fetchRequestHistory,
        audienceDays,
        fetchAudienceDays,
        login,
        logout,
        fetchConfig,
        saveConfig,
        setShowMode,
        guests,
        fetchGuests,
        addGuest,
        deleteGuest,
        resetStats,
        fetchListenStatus,
        supporters,
        fetchSupporters,
        hideSupporterName,
        fetchReports,
        fetchDiagnostics,
        testMqtt,
        testFpp,
        syncSongs,
        syncPlaylists,
        fetchPlaylists,
        fppSequences,
        fetchFppSequences,
        fppPlaylists,
        fetchFppPlaylists,
        updatePlaylist,
        skipQueueItem,
        fetchRatings,
        syncSchedule,
        fetchPlaylistSongs,
        updateSong,
        deleteSong,
        reorderPlaylists,
        reorderSongs,
        authHeaders
    };
});
