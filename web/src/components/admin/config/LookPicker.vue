<script setup>
    // Picks an FPP playlist or a sequence (looped). v-model = "playlist:Name" | "sequence:Name" | ''.
    import { computed } from 'vue';

    import { useAdminStore } from '@/stores/admin';

    const model = defineModel({ type: String, default: '' });
    defineProps({ empty: { type: String, default: 'Nothing (lights off)' }, label: { type: String, default: 'Look' } });
    const admin = useAdminStore();
    const known = computed(() => new Set([...admin.fppPlaylists.map(p => `playlist:${p}`), ...admin.fppSequences.map(s => `sequence:${s}`)]));
    const missingName = computed(() => (model.value && !known.value.has(model.value) ? model.value.slice(model.value.indexOf(':') + 1) : null));
</script>

<template>
    <select v-model="model" class="ctl ctl-sm min-w-0" :aria-label="label">
        <option value="">{{ empty }}</option>
        <option v-if="missingName" :value="model">{{ missingName }} (not found on FPP)</option>
        <optgroup v-if="admin.fppPlaylists.length" label="Playlists">
            <option v-for="p in admin.fppPlaylists" :key="'p' + p" :value="`playlist:${p}`">{{ p }}</option>
        </optgroup>
        <optgroup v-if="admin.fppSequences.length" label="Sequences (looped)">
            <option v-for="s in admin.fppSequences" :key="'s' + s" :value="`sequence:${s}`">{{ s }}</option>
        </optgroup>
    </select>
</template>
