<script setup>
    // One settings card: title, optional one-line description, optional actions on the right.
    // `collapsed` hides the body (used when a feature is switched off).
    defineProps({
        title: { type: String, required: true },
        desc: { type: String, default: '' },
        tone: { type: String, default: 'default' }, // 'default' | 'danger'
        collapsed: { type: Boolean, default: false }
    });
</script>

<template>
    <section class="rounded-xl border bg-gray-900" :class="tone === 'danger' ? 'border-red-500/30' : 'border-gray-800'">
        <header class="flex items-start justify-between gap-4 px-4 pt-4 sm:px-5" :class="collapsed ? 'pb-4' : 'pb-3'">
            <div class="min-w-0">
                <h3 class="text-[15px] font-semibold text-white">{{ title }}</h3>
                <p v-if="desc || $slots.desc" class="mt-0.5 text-xs leading-relaxed text-gray-400"><slot name="desc">{{ desc }}</slot></p>
            </div>
            <div v-if="$slots.actions" class="flex shrink-0 items-center gap-2"><slot name="actions" /></div>
        </header>
        <div v-if="!collapsed" class="px-4 pb-5 sm:px-5"><slot /></div>
    </section>
</template>
