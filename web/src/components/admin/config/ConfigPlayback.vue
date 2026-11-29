<script setup>
    // Falcon Player connection, what plays by default, show open/close sequences and idle looks.
    import { computed, ref } from 'vue';

    import { useAdminStore } from '@/stores/admin';

    import CfgCard from './CfgCard.vue';
    import CfgField from './CfgField.vue';
    import CfgToggle from './CfgToggle.vue';
    import LookPicker from './LookPicker.vue';
    import TimePick from './TimePick.vue';
    import { DAYS, SHORT, fmtTime, jsonList, lookKey, splitLook } from './helpers';

    const props = defineProps({ cfg: { type: Object, required: true }, savedAddress: { type: String, default: '' } });
    const admin = useAdminStore();
    const cfg = props.cfg;

    // ── Connection ───────────────────────────────────
    const test = ref(null);
    async function testConnection() {
        test.value = { busy: true };
        try {
            test.value = await admin.testFpp(cfg.fppAddress);
            // A working new address: refresh the lists the pickers use
            if (test.value.ok) await Promise.all([admin.fetchFppPlaylists(), admin.fetchFppSequences()]);
        } catch (e) {
            test.value = { ok: false, error: e.response?.data?.error || 'Test failed.' };
        }
    }
    const addressUnsaved = computed(() => (cfg.fppAddress || '').trim() !== (props.savedAddress || '').trim());

    const importMsg = ref({});
    async function runImport(kind) {
        importMsg.value = { ...importMsg.value, [kind]: { tone: 'busy', text: 'Importing...' } };
        try {
            const text = kind === 'playlists'
                ? (r =>
                      [
                          `${r.newPlaylists} new playlists`,
                          `${r.newSongs} new songs`,
                          r.movedSongs && `${r.movedSongs} moved`,
                          r.removedSongs && `${r.removedSongs} removed`,
                          r.keptQueued && `${r.keptQueued} kept while queued`
                      ].filter(Boolean).join(', '))(await admin.syncPlaylists())
                : (r => `${r.synced} new of ${r.total} sequences`)(await admin.syncSongs());
            if (kind === 'playlists') await admin.fetchPlaylists();
            importMsg.value = { ...importMsg.value, [kind]: { tone: 'ok', text } };
        } catch {
            importMsg.value = { ...importMsg.value, [kind]: { tone: 'err', text: 'Failed. Check the address.' } };
        }
        setTimeout(() => (importMsg.value = { ...importMsg.value, [kind]: null }), 6000);
    }

    // ── Idle looks ───────────────────────────────────
    const idle = jsonList(cfg, 'idleScheduleJson');
    const showWeek = jsonList(cfg, 'showScheduleJson');
    const hasLocation = computed(() => cfg.latitude != null && cfg.longitude != null && cfg.latitude !== '' && cfg.longitude !== '');
    const idleWeek = computed(() => DAYS.map(day => idle.value.find(e => e.day === day) ?? { day, enabled: false, playlist: '', type: 'playlist', start: hasLocation.value ? 'Sunset' : '17:00', end: '23:00' }));
    function setIdle(day, patch) {
        idle.value = idleWeek.value.map(e => (e.day === day ? { ...e, ...patch } : e));
    }
    function pickLook(e, key) {
        const { name, type } = splitLook(key);
        setIdle(e.day, { playlist: name, type, enabled: !!name });
    }
    const copied = ref(null);
    function copyToAll(src) {
        idle.value = idleWeek.value.map(e => ({ ...e, enabled: true, playlist: src.playlist, type: src.type || 'playlist', start: src.start, startOffset: src.startOffset || 0, end: src.end }));
        copied.value = src.day;
        setTimeout(() => (copied.value = null), 1800);
    }
    function showHours(day) {
        const s = showWeek.value.find(e => e.day === day);
        return s?.enabled ? `Show ${fmtTime(s.start, s.startOffset)}-${fmtTime(s.end, s.endOffset)}` : 'No show';
    }
    const idleSummary = computed(() => {
        const on = idleWeek.value.filter(e => e.enabled && e.playlist);
        if (!on.length) return 'No look picked yet';
        const names = [...new Set(on.map(e => e.playlist))];
        return `${on.length} night${on.length === 1 ? '' : 's'} a week: ${names.slice(0, 3).join(', ')}${names.length > 3 ? '...' : ''}`;
    });
    const listsMissing = computed(() => !admin.fppPlaylists.length && !admin.fppSequences.length);
</script>

<template>
    <div class="flex flex-col gap-5">
        <!-- Connection -->
        <CfgCard title="Falcon Player" desc="Where FPP lives on your network. Everything else on this page comes from it.">
            <div class="flex flex-wrap items-end gap-3">
                <CfgField label="Address" class="min-w-48 flex-1">
                    <input v-model.trim="cfg.fppAddress" class="ctl w-full font-mono" placeholder="192.168.1.100 or fpp.local" spellcheck="false" />
                </CfgField>
                <button type="button" class="btn-sec mb-px h-[38px]" :disabled="test?.busy || !cfg.fppAddress" @click="testConnection">
                    <font-awesome-icon :icon="['fas', 'bolt']" class="text-xs" />{{ test?.busy ? 'Testing...' : 'Test connection' }}
                </button>
            </div>
            <div v-if="test && !test.busy" class="mt-3 rounded-lg border px-3 py-2 text-xs" :class="test.ok ? 'border-green-500/30 bg-green-500/10 text-green-200' : 'border-red-500/30 bg-red-500/10 text-red-200'">
                <template v-if="test.ok">
                    <strong>Connected.</strong> FPP {{ test.version ? 'v' + test.version + ' ' : '' }}is {{ test.status || 'running' }}, with {{ test.playlists }} playlists and {{ test.sequences }} sequences.
                    <span v-if="addressUnsaved" class="text-green-300/80"> Save to start using this address.</span>
                </template>
                <template v-else><strong>Couldn't connect.</strong> {{ test.error }}</template>
            </div>

            <div class="mt-4 grid gap-4 border-t border-gray-800 pt-4 sm:grid-cols-[1fr_auto]">
                <div>
                    <p class="text-xs font-medium text-gray-300">Import from FPP</p>
                    <p class="mt-0.5 text-[11px] text-gray-500">Brings in new playlists and sequences so visitors can request them. Run it again after changing playlists in FPP: songs you moved follow (keeping their titles and ratings), and songs no longer in any FPP playlist are removed.</p>
                    <p v-for="k in ['playlists', 'sequences']" :key="k" v-show="importMsg[k]" class="mt-1 text-xs" :class="{ ok: 'text-green-400', err: 'text-red-400', busy: 'text-gray-400' }[importMsg[k]?.tone]">
                        {{ k === 'playlists' ? 'Playlists' : 'Sequences' }}: {{ importMsg[k]?.text }}
                    </p>
                </div>
                <div class="flex items-start gap-2">
                    <button type="button" class="btn-sec" @click="runImport('playlists')"><font-awesome-icon :icon="['fas', 'rotate']" class="text-xs" /> Playlists</button>
                    <button type="button" class="btn-sec" @click="runImport('sequences')"><font-awesome-icon :icon="['fas', 'rotate']" class="text-xs" /> Sequences</button>
                </div>
            </div>
            <CfgField label="Check FPP every" class="mt-4 w-40">
                <span class="flex items-center gap-2"><input type="number" min="2" max="60" v-model.number="cfg.fppPollingIntervalSeconds" class="ctl ctl-sm w-20" /><span class="text-xs text-gray-500">seconds</span></span>
            </CfgField>
        </CfgCard>

        <!-- Default playlist -->
        <CfgCard title="When nobody has requested a song" desc="What FPP plays between requests while the show is open.">
            <CfgField label="Default playlist" class="sm:max-w-sm">
                <select v-model="cfg.defaultPlaylistName" class="ctl w-full">
                    <option value="">None (lights stay as they are)</option>
                    <option v-if="cfg.defaultPlaylistName && !admin.playlists.some(p => p.fppPlaylistName === cfg.defaultPlaylistName)" :value="cfg.defaultPlaylistName">{{ cfg.defaultPlaylistName }}</option>
                    <option v-for="p in admin.playlists" :key="p.id" :value="p.fppPlaylistName">{{ p.fppPlaylistName }}</option>
                </select>
            </CfgField>
            <div class="mt-4 flex flex-col gap-4">
                <CfgToggle v-model="cfg.autoPlayDefault" label="Start it automatically" desc="Whenever the show is open and the queue is empty." />
                <CfgToggle v-model="cfg.interruptForUserSongs" label="Cut in for requests">
                    On: the playlist stops at once and the request plays within seconds. Off: the current song finishes first. Either way the playlist picks up where it left off afterwards.
                </CfgToggle>
            </div>
        </CfgCard>

        <!-- Open / close -->
        <CfgCard title="Show open and close" desc="A sequence that plays once as the show opens each night, and one as it closes (after any playlist lead-out). They don't replay if the app restarts.">
            <div class="grid gap-4 sm:grid-cols-2">
                <CfgField label="Opening sequence">
                    <select v-model="cfg.openSequence" class="ctl w-full">
                        <option value="">None</option>
                        <option v-if="cfg.openSequence && !admin.fppSequences.includes(cfg.openSequence)" :value="cfg.openSequence">{{ cfg.openSequence }}</option>
                        <option v-for="s in admin.fppSequences" :key="s" :value="s">{{ s }}</option>
                    </select>
                </CfgField>
                <CfgField label="Closing sequence">
                    <select v-model="cfg.closeSequence" class="ctl w-full">
                        <option value="">None</option>
                        <option v-if="cfg.closeSequence && !admin.fppSequences.includes(cfg.closeSequence)" :value="cfg.closeSequence">{{ cfg.closeSequence }}</option>
                        <option v-for="s in admin.fppSequences" :key="s" :value="s">{{ s }}</option>
                    </select>
                </CfgField>
            </div>
        </CfgCard>

        <!-- Idle -->
        <CfgCard title="Idle playlists" :collapsed="!cfg.idleEnabled">
            <template #desc>
                A static look (candy cane, warm white...) while the show is closed, picked per night. It steps aside the moment the show opens.
                <span v-if="cfg.idleEnabled" class="text-gray-300">{{ idleSummary }}.</span>
            </template>
            <template #actions><CfgToggle v-model="cfg.idleEnabled" bare label="Idle playlists" /></template>

            <p v-if="listsMissing" class="mb-3 text-xs text-amber-400">Couldn't load playlists and sequences from FPP. Test the connection above.</p>
            <div class="divide-y divide-gray-800 rounded-lg border border-gray-800">
                <div v-for="e in idleWeek" :key="e.day" class="flex flex-wrap items-center gap-x-3 gap-y-2 px-2.5 py-2 sm:px-3">
                    <input type="checkbox" :checked="e.enabled" @change="ev => setIdle(e.day, { enabled: ev.target.checked })" class="size-4 shrink-0 accent-green-500" :aria-label="`Idle look on ${e.day}`" />
                    <span class="w-32 shrink-0 leading-tight">
                        <span class="block text-sm" :class="e.enabled ? 'font-medium text-white' : 'text-gray-500'">{{ e.day }}</span>
                        <span class="block text-[10px] whitespace-nowrap text-gray-500">{{ showHours(e.day) }}</span>
                    </span>
                    <span class="order-last flex w-full flex-wrap items-center gap-1.5 lg:order-none lg:w-auto lg:min-w-0 lg:flex-1 lg:basis-0 lg:flex-nowrap">
                        <LookPicker :model-value="lookKey(e.playlist, e.type)" @update:model-value="k => pickLook(e, k)" :label="`Look on ${e.day}`" class="w-full lg:w-0 lg:min-w-32 lg:flex-1" />
                        <span v-if="e.enabled" class="flex shrink-0 items-center gap-1.5">
                            <TimePick :model-value="e.start" @update:model-value="v => setIdle(e.day, { start: v })" :offset="e.startOffset || 0" @update:offset="v => setIdle(e.day, { startOffset: v })" :label="`${e.day} idle from`" />
                            <span class="text-xs text-gray-500">to</span>
                            <TimePick :model-value="e.end" @update:model-value="v => setIdle(e.day, { end: v })" :sun="false" fallback="23:00" :label="`${e.day} idle until`" />
                        </span>
                    </span>
                    <button v-if="e.playlist" type="button" class="ml-auto shrink-0 rounded-md px-2 py-1 text-[11px] text-gray-400 hover:bg-gray-800 hover:text-gray-200 lg:ml-0" @click="copyToAll(e)" :title="`Use ${SHORT[e.day]}'s look and hours every night`">
                        <font-awesome-icon :icon="['fas', copied === e.day ? 'check' : 'copy']" class="mr-1" />{{ copied === e.day ? 'Copied' : 'All nights' }}
                    </button>
                </div>
            </div>
            <p class="mt-3 text-[11px] leading-relaxed text-gray-500">Runs during the season in Automatic mode only. When the show opens the look stops at once; when its hours end it finishes the current loop (and the playlist's lead-out) and goes dark. Special dates can change a single night.</p>
        </CfgCard>
    </div>
</template>
