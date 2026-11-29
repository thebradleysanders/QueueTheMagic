<script setup>
    // A small segmented choice: [{ value, label }]
    const model = defineModel({ type: String, default: '' });
    defineProps({
        options: { type: Array, required: true },
        label: { type: String, default: '' }
    });
</script>

<template>
    <div class="inline-flex overflow-hidden rounded-lg border border-gray-700" role="radiogroup" :aria-label="label">
        <button
            v-for="(o, i) in options"
            :key="o.value"
            type="button"
            role="radio"
            :aria-checked="model === o.value"
            @click="model = o.value"
            class="px-2.5 py-1 text-xs whitespace-nowrap transition"
            :class="[model === o.value ? 'bg-gray-200 font-medium text-gray-900' : 'text-gray-400 hover:bg-gray-800 hover:text-gray-200', i ? 'border-l border-gray-700' : '']"
        >
            {{ o.label }}
        </button>
    </div>
</template>
