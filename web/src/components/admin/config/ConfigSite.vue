<script setup>
    // Site name, FM station, social links and MQTT.
    import { ref } from 'vue';

    import { useAdminStore } from '@/stores/admin';

    import CfgCard from './CfgCard.vue';
    import CfgField from './CfgField.vue';
    import CfgToggle from './CfgToggle.vue';
    import { jsonList } from './helpers';

    const props = defineProps({ cfg: { type: Object, required: true } });
    const admin = useAdminStore();
    const cfg = props.cfg;

    const links = jsonList(cfg, 'socialMediaJson');
    const setLink = (i, patch) => (links.value = links.value.map((l, j) => (j === i ? { ...l, ...patch } : l)));
    const PLATFORMS = ['facebook', 'instagram', 'tiktok', 'youtube', 'x', 'threads', 'website'];

    const mqttMsg = ref(null);
    async function testMqtt() {
        try {
            await admin.testMqtt();
            mqttMsg.value = { ok: true, text: 'Test message sent. Check your broker (topic ' + (cfg.mqttTopicPrefix || 'qtm') + '/test).' };
        } catch {
            mqttMsg.value = { ok: false, text: "Couldn't send. Save first, then check the broker settings." };
        }
        setTimeout(() => (mqttMsg.value = null), 5000);
    }
</script>

<template>
    <div class="flex flex-col gap-5">
        <CfgCard title="Site">
            <div class="grid gap-4 sm:grid-cols-2">
                <CfgField label="Show name" hint="In the header and browser tab."><input v-model="cfg.siteName" maxlength="100" class="ctl w-full" /></CfgField>
                <CfgField label="FM radio station" hint="Optional. Shown on the Info page."><input v-model="cfg.fmRadioStation" class="ctl w-full" placeholder="e.g. 90.5 FM" /></CfgField>
            </div>
        </CfgCard>

        <CfgCard title="Social links" desc="Shown as icons on the site.">
            <template #actions>
                <button type="button" class="btn-sec" @click="links = [...links, { platform: '', url: '' }]"><span class="text-green-400">+</span> Add link</button>
            </template>
            <datalist id="qtm-platforms"><option v-for="p in PLATFORMS" :key="p" :value="p" /></datalist>
            <p v-if="!links.length" class="rounded-lg border border-dashed border-gray-700 px-4 py-4 text-center text-xs text-gray-500">No links yet.</p>
            <div class="flex flex-col gap-2">
                <div v-for="(l, i) in links" :key="i" class="flex flex-wrap gap-2 sm:flex-nowrap">
                    <input :value="l.platform" @input="e => setLink(i, { platform: e.target.value })" list="qtm-platforms" class="ctl w-full sm:w-40" placeholder="facebook" aria-label="Platform" />
                    <input :value="l.url" @input="e => setLink(i, { url: e.target.value })" class="ctl min-w-0 flex-1" placeholder="https://..." aria-label="Link" />
                    <button type="button" @click="links = links.filter((_, j) => j !== i)" class="shrink-0 rounded-md px-2 text-gray-500 hover:bg-gray-800 hover:text-red-300" aria-label="Remove link">
                        <font-awesome-icon :icon="['fas', 'xmark']" />
                    </button>
                </div>
            </div>
        </CfgCard>

        <CfgCard title="MQTT" :collapsed="!cfg.mqttEnabled">
            <template #desc>
                Optional. Sends events (requests, donations, now playing) to an MQTT broker for Home Assistant, signs or props, and lets you switch the show with
                <span class="font-mono text-gray-300">{{ cfg.mqttTopicPrefix || 'qtm' }}/control/show</span>.
                <a href="https://github.com/thebradleysanders/QueueTheMagic/blob/main/docs/MQTT.md" target="_blank" rel="noopener" class="text-blue-400 hover:underline">Guide</a>
            </template>
            <template #actions><CfgToggle v-model="cfg.mqttEnabled" bare label="MQTT" /></template>

            <div class="grid gap-4 sm:grid-cols-[1fr_7rem]">
                <CfgField label="Broker address"><input v-model="cfg.mqttBrokerHost" class="ctl w-full font-mono" placeholder="192.168.1.50" spellcheck="false" /></CfgField>
                <CfgField label="Port"><input type="number" v-model.number="cfg.mqttBrokerPort" class="ctl w-full" /></CfgField>
                <CfgField label="Username" hint="Optional"><input v-model="cfg.mqttUsername" class="ctl w-full" autocomplete="off" /></CfgField>
                <CfgField label="Password" hint="Optional" class="sm:col-span-1"><input type="password" v-model="cfg.mqttPassword" class="ctl w-full" autocomplete="new-password" /></CfgField>
                <CfgField label="Topic prefix"><input v-model="cfg.mqttTopicPrefix" class="ctl w-full font-mono" placeholder="qtm" /></CfgField>
            </div>
            <div class="mt-4 flex items-center gap-3">
                <button type="button" class="btn-sec" @click="testMqtt">Send test message</button>
                <span v-if="mqttMsg" class="text-xs" :class="mqttMsg.ok ? 'text-green-400' : 'text-red-400'">{{ mqttMsg.text }}</span>
            </div>
        </CfgCard>
    </div>
</template>
