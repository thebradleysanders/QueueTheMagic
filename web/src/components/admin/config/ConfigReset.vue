<script setup>
    // Clear for a new season (acts immediately, not part of Save).
    import { ref } from 'vue';

    import { useAdminStore } from '@/stores/admin';

    import CfgCard from './CfgCard.vue';

    const admin = useAdminStore();
    const confirmText = ref('');
    const busy = ref(false);
    const result = ref(null);

    async function reset() {
        busy.value = true;
        try {
            const r = await admin.resetStats();
            result.value = { ok: true, text: `Done. Cleared ${r.donations} donations, ${r.history} played songs, ${r.ratings} ratings, ${r.visits} visits and ${r.listens} listen sessions.` };
            confirmText.value = '';
            await admin.fetchSupporters?.();
        } catch {
            result.value = { ok: false, text: 'Reset failed.' };
        } finally {
            busy.value = false;
        }
    }
</script>

<template>
    <div class="flex flex-col gap-5">
        <CfgCard title="Clear for a new season" tone="danger" desc="A clean slate for next year's show. This can't be undone.">
            <div class="grid gap-4 text-xs sm:grid-cols-2">
                <div class="rounded-lg border border-red-500/20 bg-red-500/5 p-3">
                    <p class="mb-1.5 font-medium text-red-200">Cleared</p>
                    <ul class="list-disc space-y-0.5 pl-4 text-gray-300">
                        <li>All donations, so the goal restarts at $0</li>
                        <li>The supporters list and live activity feed</li>
                        <li>Song ratings and played history</li>
                        <li>Visitor, cheer and Listen-live stats</li>
                    </ul>
                </div>
                <div class="rounded-lg border border-gray-800 p-3">
                    <p class="mb-1.5 font-medium text-gray-200">Kept</p>
                    <ul class="list-disc space-y-0.5 pl-4 text-gray-400">
                        <li>Songs, playlists and all settings</li>
                        <li>Friends &amp; family passes</li>
                        <li>Anything still waiting in the queue</li>
                    </ul>
                </div>
            </div>
            <div class="mt-4 flex flex-wrap items-center gap-2">
                <input v-model="confirmText" class="ctl ctl-sm w-48" placeholder="Type CLEAR to confirm" aria-label="Type CLEAR to confirm" />
                <button type="button" :disabled="confirmText.trim().toUpperCase() !== 'CLEAR' || busy" @click="reset" class="rounded-lg border border-red-500/40 bg-red-500/15 px-4 py-1.5 text-sm font-medium text-red-200 hover:bg-red-500/25 disabled:opacity-40">
                    {{ busy ? 'Clearing...' : 'Clear for new season' }}
                </button>
            </div>
            <p v-if="result" class="mt-3 text-xs" :class="result.ok ? 'text-green-400' : 'text-red-400'">{{ result.text }}</p>
        </CfgCard>
    </div>
</template>
