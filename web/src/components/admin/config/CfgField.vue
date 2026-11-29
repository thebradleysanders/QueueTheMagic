<script setup>
    // Label above a control, optional hint below it.
    defineProps({
        label: { type: String, default: '' },
        hint: { type: String, default: '' }
    });
</script>

<template>
    <label class="block min-w-0">
        <span v-if="label" class="mb-1 block text-xs font-medium text-gray-300">{{ label }}</span>
        <slot />
        <span v-if="hint || $slots.hint" class="mt-1 block text-[11px] leading-snug text-gray-500"><slot name="hint">{{ hint }}</slot></span>
    </label>
</template>
