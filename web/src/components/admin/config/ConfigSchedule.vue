<script setup>
    // Season dates, weekly show hours (with location for Sunset/Dusk) and special dates.
    import { computed, ref } from 'vue';

    import { useAdminStore } from '@/stores/admin';

    import CfgCard from './CfgCard.vue';
    import CfgField from './CfgField.vue';
    import LookPicker from './LookPicker.vue';
    import Segmented from './Segmented.vue';
    import TimePick from './TimePick.vue';
    import { DAYS, SHORT, dayOf, fmtTime, isSun, isoLocal, jsonList, lookKey, parseIso, prettyDate, splitLook, todayIso } from './helpers';

    const props = defineProps({ cfg: { type: Object, required: true } });
    const emit = defineEmits(['reload']);
    const admin = useAdminStore();
    const cfg = props.cfg;

    // ── Season ───────────────────────────────────────
    const seasonStatus = computed(() => {
        const today = todayIso();
        const s = cfg.seasonStart, e = cfg.seasonEnd;
        const days = (a, b) => Math.round((parseIso(b) - parseIso(a)) / 86400000);
        if (s && today < s) {
            const n = days(today, s);
            return { tone: 'wait', text: `Starts ${n === 1 ? 'tomorrow' : `in ${n} days`} (${prettyDate(s)})` };
        }
        if (e && today > e) return { tone: 'off', text: `Ended ${prettyDate(e)}` };
        if (e) {
            const n = days(today, e);
            return { tone: 'on', text: `Running now, ${n === 0 ? 'last day today' : `${n} day${n === 1 ? '' : 's'} left`}` };
        }
        return { tone: 'on', text: s ? 'Running now, no end date' : 'No dates set: the season never ends' };
    });

    // ── Weekly hours ─────────────────────────────────
    const schedule = jsonList(cfg, 'showScheduleJson');
    const week = computed(() => DAYS.map(day => schedule.value.find(e => e.day === day) ?? { day, start: '17:00', end: '22:00', enabled: false }));
    function setDay(day, patch) {
        schedule.value = week.value.map(e => (e.day === day ? { ...e, ...patch } : e));
    }
    const copied = ref(null);
    function copyToAll(src) {
        schedule.value = week.value.map(e => ({ ...e, enabled: true, start: src.start, end: src.end, startOffset: src.startOffset || 0, endOffset: src.endOffset || 0 }));
        copied.value = src.day;
        setTimeout(() => (copied.value = null), 1800);
    }
    const hasLocation = computed(() => cfg.latitude != null && cfg.longitude != null && cfg.latitude !== '' && cfg.longitude !== '');
    const usesSun = computed(() => week.value.some(e => e.enabled && (isSun(e.start) || isSun(e.end))) || overrides.value.some(o => o.show === 'hours' && (isSun(o.showStart) || isSun(o.showEnd))));
    const openDays = computed(() => week.value.filter(e => e.enabled).length);

    const importMsg = ref(null);
    async function importFromFpp() {
        importMsg.value = { tone: 'busy', text: 'Importing...' };
        try {
            const r = await admin.syncSchedule();
            importMsg.value = r.synced ? { tone: 'ok', text: `Imported ${r.daysEnabled} show days from ${r.totalEntries} FPP schedule entries.` } : { tone: 'err', text: r.message };
            if (r.synced) emit('reload');
        } catch {
            importMsg.value = { tone: 'err', text: 'Import failed. Check the FPP connection.' };
        }
        setTimeout(() => (importMsg.value = null), 5000);
    }

    // ── Special dates ────────────────────────────────
    const overrides = jsonList(cfg, 'dateOverridesJson');
    const idleWeek = jsonList(cfg, 'idleScheduleJson');
    function addDate() {
        const used = new Set(overrides.value.map(o => o.date));
        const d = new Date();
        while (used.has(isoLocal(d))) d.setDate(d.getDate() + 1);
        overrides.value = [{ date: isoLocal(d), label: '', show: 'closed', idle: 'weekly' }, ...overrides.value];
    }
    function setDate(i, patch) {
        overrides.value = overrides.value.map((o, j) => (j === i ? { ...o, ...patch } : o));
    }
    function removeDate(i) {
        overrides.value = overrides.value.filter((_, j) => j !== i);
    }
    function setShow(i, mode) {
        const o = overrides.value[i];
        const patch = { show: mode };
        if (mode === 'hours' && !o.showStart) {
            const w = week.value.find(e => e.day === dayOf(o.date));
            Object.assign(patch, w?.enabled ? { showStart: w.start, showEnd: w.end, showStartOffset: w.startOffset || 0, showEndOffset: w.endOffset || 0 } : { showStart: '17:00', showEnd: '22:00' });
        }
        setDate(i, patch);
    }
    function setIdle(i, mode) {
        const o = overrides.value[i];
        const patch = { idle: mode };
        if (mode === 'custom' && !o.idleStart) {
            const w = idleWeek.value.find(e => e.day === dayOf(o.date));
            Object.assign(patch, { idlePlaylist: w?.playlist || '', idleType: w?.type || 'playlist', idleStart: w?.start || (hasLocation.value ? 'Sunset' : '17:00'), idleEnd: w?.end || '23:00' });
        }
        setDate(i, patch);
    }
    function normalShow(iso) {
        const w = week.value.find(e => e.day === dayOf(iso));
        return w?.enabled ? `${fmtTime(w.start, w.startOffset)} to ${fmtTime(w.end, w.endOffset)}` : 'closed';
    }
    function normalIdle(iso) {
        const w = idleWeek.value.find(e => e.day === dayOf(iso));
        return cfg.idleEnabled && w?.enabled && w.playlist ? `${w.playlist}, ${fmtTime(w.start)} to ${fmtTime(w.end)}` : 'none';
    }
    const dupes = computed(() => {
        const seen = new Set(), d = new Set();
        for (const o of overrides.value) (seen.has(o.date) ? d : seen).add(o.date);
        return d;
    });
    const showOpts = [{ value: 'weekly', label: 'Normal' }, { value: 'hours', label: 'Special hours' }, { value: 'closed', label: 'Closed' }];
    const idleOpts = [{ value: 'weekly', label: 'Normal' }, { value: 'custom', label: 'Special look' }, { value: 'off', label: 'Off' }];
</script>

<template>
    <div class="flex flex-col gap-5">
        <!-- Season -->
        <CfgCard title="Season" desc="In Automatic mode the show runs only between these dates and inside the weekly hours. The override at the top of the page beats both.">
            <div class="grid gap-4 sm:grid-cols-2">
                <CfgField label="First night">
                    <input type="date" v-model="cfg.seasonStart" class="ctl w-full" />
                </CfgField>
                <CfgField label="Last night">
                    <input type="date" v-model="cfg.seasonEnd" :min="cfg.seasonStart || undefined" class="ctl w-full" />
                </CfgField>
            </div>
            <p class="mt-3 flex items-center gap-2 text-xs">
                <span class="size-2 rounded-full" :class="{ on: 'bg-green-500', wait: 'bg-amber-400', off: 'bg-gray-500' }[seasonStatus.tone]" />
                <span class="text-gray-300">{{ seasonStatus.text }}</span>
            </p>
            <CfgField label="Message when the show is closed" hint="Shown to visitors outside the season and show hours." class="mt-4">
                <textarea v-model="cfg.offSeasonMessage" rows="2" class="ctl w-full resize-none" placeholder="The holiday light show is not running right now. Check back soon!" />
            </CfgField>
        </CfgCard>

        <!-- Weekly hours -->
        <CfgCard title="Weekly show hours" :desc="`Open ${openDays} night${openDays === 1 ? '' : 's'} a week. Listed on the public Info page.`">
            <template #actions>
                <button type="button" class="btn-sec" @click="importFromFpp"><font-awesome-icon :icon="['fas', 'calendar-days']" class="text-xs" /> Import from FPP</button>
            </template>
            <p v-if="importMsg" class="mb-3 text-xs" :class="{ ok: 'text-green-400', err: 'text-red-400', busy: 'text-gray-400' }[importMsg.tone]">{{ importMsg.text }}</p>

            <div class="divide-y divide-gray-800 rounded-lg border border-gray-800">
                <div v-for="e in week" :key="e.day" class="flex flex-wrap items-center gap-x-3 gap-y-2 px-2.5 py-2 sm:px-3">
                    <input type="checkbox" :checked="e.enabled" @change="ev => setDay(e.day, { enabled: ev.target.checked })" class="size-4 shrink-0 accent-green-500" :aria-label="`Show on ${e.day}`" />
                    <span class="w-24 shrink-0 text-sm" :class="e.enabled ? 'font-medium text-white' : 'text-gray-500'">{{ e.day }}</span>
                    <template v-if="e.enabled">
                        <span class="order-last flex w-full flex-wrap items-center gap-1.5 sm:order-none sm:w-auto sm:flex-1">
                            <TimePick :model-value="e.start" @update:model-value="v => setDay(e.day, { start: v })" :offset="e.startOffset || 0" @update:offset="v => setDay(e.day, { startOffset: v })" fallback="17:00" :label="`${e.day} opens`" />
                            <span class="text-xs text-gray-500">to</span>
                            <TimePick :model-value="e.end" @update:model-value="v => setDay(e.day, { end: v })" :offset="e.endOffset || 0" @update:offset="v => setDay(e.day, { endOffset: v })" fallback="22:00" :sun="isSun(e.end)" :label="`${e.day} closes`" />
                        </span>
                        <button type="button" class="ml-auto shrink-0 rounded-md px-2 py-1 text-[11px] text-gray-400 hover:bg-gray-800 hover:text-gray-200" @click="copyToAll(e)" :title="`Use ${SHORT[e.day]}'s hours every night`">
                            <font-awesome-icon :icon="['fas', copied === e.day ? 'check' : 'copy']" class="mr-1" />{{ copied === e.day ? 'Copied' : 'All nights' }}
                        </button>
                    </template>
                    <span v-else class="text-xs text-gray-600">Closed</span>
                </div>
            </div>

            <div class="mt-4 flex flex-wrap items-end gap-3">
                <CfgField label="Latitude" class="w-32"><input type="number" step="any" min="-90" max="90" v-model.number="cfg.latitude" class="ctl ctl-sm w-full" placeholder="41.88" /></CfgField>
                <CfgField label="Longitude" class="w-32"><input type="number" step="any" min="-180" max="180" v-model.number="cfg.longitude" class="ctl ctl-sm w-full" placeholder="-87.63" /></CfgField>
                <p class="mb-1.5 min-w-48 flex-1 text-[11px] text-gray-500">Your location, used to work out Sunset and Dusk. Imported from FPP with the schedule.</p>
            </div>
            <p v-if="usesSun && !hasLocation" class="mt-3 rounded-lg border border-amber-500/40 bg-amber-500/10 px-3 py-2 text-xs text-amber-200">Some times use Sunset or Dusk but no location is set, so those nights count as <strong>closed</strong>. Add your latitude and longitude.</p>
        </CfgCard>

        <!-- Special dates -->
        <CfgCard title="Special dates" desc="Change one day without touching the weekly hours: late on Christmas Eve, a night off for a storm, a different idle look. Changed hours show on the public Info page.">
            <template #actions>
                <button type="button" class="btn-sec" @click="addDate"><span class="text-green-400">+</span> Add date</button>
            </template>
            <p v-if="!overrides.length" class="rounded-lg border border-dashed border-gray-700 px-4 py-5 text-center text-xs text-gray-500">No special dates yet.</p>
            <div class="flex flex-col gap-3">
                <div v-for="(o, i) in overrides" :key="i" class="rounded-lg border border-gray-800 bg-gray-950/40 p-3" :class="o.date < todayIso() ? 'opacity-60' : ''">
                    <div class="flex flex-wrap items-center gap-2">
                        <input type="date" :value="o.date" @change="ev => setDate(i, { date: ev.target.value })" class="ctl ctl-sm" aria-label="Date" />
                        <span class="hidden text-xs text-gray-500 sm:inline">{{ prettyDate(o.date, { weekday: 'long' }) }}</span>
                        <input :value="o.label" @input="ev => setDate(i, { label: ev.target.value })" maxlength="60" placeholder="Name, e.g. Christmas Eve" class="ctl ctl-sm min-w-0 flex-1" aria-label="Name" />
                        <span v-if="o.date < todayIso()" class="text-[11px] text-gray-500">Past</span>
                        <button type="button" @click="removeDate(i)" class="shrink-0 rounded-md px-2 py-1 text-gray-500 hover:bg-gray-800 hover:text-red-300" aria-label="Remove this date" title="Remove">
                            <font-awesome-icon :icon="['fas', 'xmark']" />
                        </button>
                    </div>
                    <p v-if="dupes.has(o.date)" class="mt-1 text-xs text-amber-400">Listed more than once; the last one is used.</p>

                    <div class="mt-3 grid gap-2 sm:grid-cols-[3.5rem_1fr] sm:items-center">
                        <span class="text-xs text-gray-400">Show</span>
                        <div class="flex flex-wrap items-center gap-2">
                            <Segmented :model-value="o.show || 'weekly'" @update:model-value="v => setShow(i, v)" :options="showOpts" label="Show on this date" />
                            <span v-if="(o.show || 'weekly') === 'weekly'" class="text-[11px] text-gray-500">{{ normalShow(o.date) }}</span>
                            <span v-if="o.show === 'hours'" class="flex flex-wrap items-center gap-1.5">
                                <TimePick :model-value="o.showStart" @update:model-value="v => setDate(i, { showStart: v })" :offset="o.showStartOffset || 0" @update:offset="v => setDate(i, { showStartOffset: v })" label="Opens" />
                                <span class="text-xs text-gray-500">to</span>
                                <TimePick :model-value="o.showEnd" @update:model-value="v => setDate(i, { showEnd: v })" :sun="false" fallback="22:00" label="Closes" />
                            </span>
                        </div>
                        <span class="text-xs text-gray-400">Idle</span>
                        <div class="flex flex-wrap items-center gap-2">
                            <Segmented :model-value="o.idle || 'weekly'" @update:model-value="v => setIdle(i, v)" :options="idleOpts" label="Idle look on this date" />
                            <span v-if="(o.idle || 'weekly') === 'weekly'" class="text-[11px] text-gray-500">{{ normalIdle(o.date) }}</span>
                            <template v-if="o.idle === 'custom'">
                                <LookPicker :model-value="lookKey(o.idlePlaylist, o.idleType)" @update:model-value="k => setDate(i, { idlePlaylist: splitLook(k).name, idleType: splitLook(k).type })" empty="Pick a look" class="w-full sm:w-56" />
                                <span class="flex flex-wrap items-center gap-1.5">
                                    <TimePick :model-value="o.idleStart" @update:model-value="v => setDate(i, { idleStart: v })" :offset="o.idleStartOffset || 0" @update:offset="v => setDate(i, { idleStartOffset: v })" label="Idle from" />
                                    <span class="text-xs text-gray-500">to</span>
                                    <TimePick :model-value="o.idleEnd" @update:model-value="v => setDate(i, { idleEnd: v })" :sun="false" fallback="23:00" label="Idle until" />
                                </span>
                            </template>
                        </div>
                    </div>
                    <p v-if="o.idle === 'custom' && !cfg.idleEnabled" class="mt-2 text-xs text-amber-400">Idle playlists are switched off (Lights &amp; playback), so this look won't play.</p>
                </div>
            </div>
        </CfgCard>
    </div>
</template>
