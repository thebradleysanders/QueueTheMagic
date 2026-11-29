<script setup>
    // A dollar amount with a $ prefix.
    const model = defineModel({ type: [Number, String], default: 0 });
    defineProps({ min: { type: Number, default: 0 }, step: { type: Number, default: 0.01 }, label: { type: String, default: '' } });
</script>

<template>
    <span class="relative block">
        <span class="pointer-events-none absolute inset-y-0 left-3 flex items-center text-sm text-gray-500">$</span>
        <input type="number" :min="min" :step="step" v-model.number="model" class="ctl w-full pl-7 tabular-nums" :aria-label="label || undefined" />
    </span>
</template>
