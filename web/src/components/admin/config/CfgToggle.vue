<script setup>
    // An on/off switch with a label and an optional explanation. `bare` = just the switch.
    const model = defineModel({ type: Boolean, default: false });
    defineProps({
        label: { type: String, default: '' },
        desc: { type: String, default: '' },
        bare: { type: Boolean, default: false }
    });
</script>

<template>
    <label class="group flex cursor-pointer items-start gap-3" :class="bare ? 'items-center' : ''">
        <span class="relative mt-0.5 inline-flex h-5 w-9 shrink-0 items-center rounded-full transition" :class="model ? 'bg-green-600' : 'bg-gray-700 group-hover:bg-gray-600'">
            <input type="checkbox" v-model="model" class="peer absolute inset-0 cursor-pointer opacity-0" :aria-label="bare ? label : undefined" />
            <span class="pointer-events-none inline-block size-4 rounded-full bg-white shadow transition peer-focus-visible:ring-2 peer-focus-visible:ring-green-400" :class="model ? 'translate-x-4.5' : 'translate-x-0.5'" />
        </span>
        <span v-if="!bare" class="min-w-0">
            <span class="block text-sm text-gray-100">{{ label }}</span>
            <span v-if="desc || $slots.default" class="mt-0.5 block text-xs leading-relaxed text-gray-500"><slot>{{ desc }}</slot></span>
        </span>
    </label>
</template>
