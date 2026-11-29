<script setup>
    // A time that can be a clock time ("17:30") or a sun time ("Dusk") with an offset in minutes.
    // v-model = the time text, v-model:offset = minutes (only meaningful for sun times).
    import { computed } from 'vue';

    const value = defineModel({ type: String, default: '' });
    const offset = defineModel('offset', { type: Number, default: 0 });
    const props = defineProps({
        sun: { type: Boolean, default: true }, // offer Sunset / Dusk / ...
        fallback: { type: String, default: '17:00' },
        label: { type: String, default: 'Time' }
    });

    const SUN = ['Dawn', 'Sunrise', 'Sunset', 'Dusk'];
    const sunLabel = v => SUN.find(s => s.toLowerCase() === String(v ?? '').toLowerCase().replace(/\s/g, ''));
    const mode = computed(() => sunLabel(value.value) ?? 'time');
    // Dawn / Sunrise only show up if a schedule imported from FPP already uses them
    const sunOptions = computed(() => SUN.filter(s => s === 'Sunset' || s === 'Dusk' || s === mode.value));

    function setMode(m) {
        if (m === 'time') {
            value.value = props.fallback;
            offset.value = 0;
        } else value.value = m;
    }
</script>

<template>
    <span class="inline-flex items-center gap-1">
        <select v-if="sun" :value="mode" @change="e => setMode(e.target.value)" class="ctl ctl-sm pr-1! pl-2!" :aria-label="`${label}: kind`">
            <option value="time">Time</option>
            <option v-for="s in sunOptions" :key="s" :value="s">{{ s }}</option>
        </select>
        <input v-if="mode === 'time'" type="time" :value="value" @change="e => (value = e.target.value)" class="ctl ctl-sm w-[6.35rem] px-1.5!" :aria-label="label" />
        <span v-else class="inline-flex items-center gap-1">
            <input type="number" step="5" :value="offset" @change="e => (offset = Number(e.target.value) || 0)" class="ctl ctl-sm w-16 text-right" :aria-label="`${label}: minutes before or after`" title="Minutes before (-) or after (+)" />
            <span class="text-[11px] text-gray-500">min</span>
        </span>
    </span>
</template>
