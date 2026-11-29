<script setup>
    // Friends & family passes (managed live, not with Save) and Listen live.
    import { onUnmounted, ref } from 'vue';

    import { useAdminStore } from '@/stores/admin';

    import CfgCard from './CfgCard.vue';
    import CfgField from './CfgField.vue';
    import CfgToggle from './CfgToggle.vue';

    const props = defineProps({ cfg: { type: Object, required: true } });
    const admin = useAdminStore();
    const cfg = props.cfg;

    // ── Passes ───────────────────────────────────────
    const newName = ref('');
    const msg = ref(null);
    const flash = (text, tone = 'ok', ms = 5000) => {
        msg.value = { text, tone };
        setTimeout(() => (msg.value = null), ms);
    };
    async function addPass() {
        const name = newName.value.trim();
        if (!name) return;
        try {
            const g = await admin.addGuest(name);
            newName.value = '';
            flash(`Pass created. ${g.name}'s code is ${g.code}.`, 'ok', 8000);
        } catch (e) {
            flash(e.response?.data?.error || 'Could not add the pass.', 'err');
        }
    }
    async function copy(g, what) {
        const text = what === 'code' ? g.code : `${window.location.origin}/?guest=${g.code}`;
        try {
            await navigator.clipboard.writeText(text);
            flash(what === 'code' ? `Copied ${g.name}'s code.` : `Copied ${g.name}'s sign-in link.`);
        } catch {
            flash(text);
        }
    }
    async function remove(g) {
        if (!window.confirm(`Delete ${g.name}'s pass? They'll be signed out and can't request songs any more.`)) return;
        await admin.deleteGuest(g.id);
    }

    // ── Listen live status ───────────────────────────
    const listen = ref(null);
    async function refresh() {
        try {
            listen.value = await admin.fetchListenStatus();
        } catch {
            listen.value = null;
        }
    }
    refresh();
    const timer = setInterval(refresh, 10000);
    onUnmounted(() => clearInterval(timer));
</script>

<template>
    <div class="flex flex-col gap-5">
        <CfgCard title="Friends & family" :collapsed="!cfg.guestPassesEnabled">
            <template #desc>Personal codes for people you know. They can see the show any time and request songs for free, even outside show hours or before the season opens.</template>
            <template #actions><CfgToggle v-model="cfg.guestPassesEnabled" bare label="Friends & family passes" /></template>

            <p class="flex flex-wrap items-center gap-2 text-sm text-gray-200">
                Each guest gets up to
                <input type="number" min="1" max="200" v-model.number="cfg.guestMaxSongsPerWindow" class="ctl ctl-sm w-16 text-center" aria-label="Free songs per guest" />
                free songs every {{ cfg.rateLimitWindowMinutes }} minutes.
            </p>

            <form class="mt-4 flex gap-2" @submit.prevent="addPass">
                <input v-model="newName" maxlength="30" placeholder="Name, e.g. Grandma Sue" class="ctl min-w-0 flex-1" aria-label="New guest name" />
                <button type="submit" class="btn-sec shrink-0" :disabled="!newName.trim()"><span class="text-green-400">+</span> Create pass</button>
            </form>
            <p v-if="msg" class="mt-2 text-xs" :class="msg.tone === 'err' ? 'text-red-400' : 'text-green-400'">{{ msg.text }}</p>
            <p class="mt-1 text-[11px] text-gray-500">Passes are created and deleted straight away (no need to save).</p>

            <div v-if="admin.guests.length" class="mt-4 divide-y divide-gray-800 rounded-lg border border-gray-800">
                <div v-for="g in admin.guests" :key="g.id" class="flex flex-wrap items-center gap-x-3 gap-y-2 px-3 py-2">
                    <span class="min-w-0 flex-1 truncate text-sm text-gray-100">{{ g.name }}</span>
                    <span class="text-[11px] text-gray-500">{{ g.requestCount }} request{{ g.requestCount === 1 ? '' : 's' }}</span>
                    <button type="button" @click="copy(g, 'code')" class="rounded bg-gray-800 px-2 py-1 font-mono text-sm tracking-widest text-yellow-300 hover:bg-gray-700" title="Copy code">{{ g.code }}</button>
                    <button type="button" @click="copy(g, 'link')" class="rounded-md px-2 py-1 text-xs text-gray-300 hover:bg-gray-800">Copy link</button>
                    <button type="button" @click="remove(g)" class="rounded-md px-2 py-1 text-xs text-gray-500 hover:bg-gray-800 hover:text-red-300">Delete</button>
                </div>
            </div>
            <p v-else class="mt-4 rounded-lg border border-dashed border-gray-700 px-4 py-4 text-center text-xs text-gray-500">No passes yet.</p>
        </CfgCard>

        <CfgCard title="Listen live" :collapsed="!cfg.listenEnabled">
            <template #desc>Visitors hear the show on their phone, about a quarter of a second behind the lights, through this site's normal address.</template>
            <template #actions>
                <span v-if="listen" class="hidden rounded-full px-2 py-0.5 text-[11px] font-medium sm:inline" :class="listen.live ? 'bg-green-500/15 text-green-300' : 'bg-gray-800 text-gray-400'">
                    {{ listen.live ? `Audio arriving · ${listen.listeners} listening` : 'No audio from FPP' }}
                </span>
                <CfgToggle v-model="cfg.listenEnabled" bare label="Listen live" />
            </template>

            <CfgField label="Most listeners at once" hint="Each uses about 64 kbps of your upload." class="w-48">
                <input type="number" min="1" max="500" v-model.number="cfg.listenMaxListeners" class="ctl w-full" />
            </CfgField>
            <details class="mt-4 rounded-lg border border-gray-800 px-3 py-2 text-xs text-gray-400">
                <summary class="cursor-pointer text-gray-300">Setting it up in FPP</summary>
                <ol class="mt-2 list-decimal space-y-1 pl-5">
                    <li>In FPP, turn on <strong>Opus RTP Audio Streaming</strong>.</li>
                    <li>Send it to this server's LAN address on UDP port <span class="font-mono text-gray-200">{{ listen?.port ?? 5004 }}</span>. Don't forward that port to the internet.</li>
                    <li>The Listen button appears for visitors as soon as audio arrives.</li>
                </ol>
                <a href="https://github.com/thebradleysanders/QueueTheMagic/blob/main/docs/LISTEN.md" target="_blank" rel="noopener" class="mt-2 inline-block text-blue-400 hover:underline">Full setup guide</a>
            </details>
        </CfgCard>
    </div>
</template>
