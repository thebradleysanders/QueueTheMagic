<script setup>
    // The Config tab: a section menu plus one section at a time. Edits go straight into `cfg`
    // (the dashboard's working copy); the dashboard owns Save / Discard.
    import { computed } from 'vue';

    import AdminSubNav from '@/components/AdminSubNav.vue';

    import ConfigAudience from './ConfigAudience.vue';
    import ConfigPlayback from './ConfigPlayback.vue';
    import ConfigRequests from './ConfigRequests.vue';
    import ConfigReset from './ConfigReset.vue';
    import ConfigSchedule from './ConfigSchedule.vue';
    import ConfigSite from './ConfigSite.vue';

    const props = defineProps({
        cfg: { type: Object, required: true },
        saved: { type: Object, default: null } // last saved config, for the per-section dots
    });
    const section = defineModel('section', { type: String, default: 'schedule' });
    defineEmits(['reload']);

    // Which settings live in which section (for the "unsaved" dots)
    const FIELDS = {
        schedule: ['seasonStart', 'seasonEnd', 'offSeasonMessage', 'showScheduleJson', 'latitude', 'longitude', 'dateOverridesJson'],
        playback: ['fppAddress', 'fppPollingIntervalSeconds', 'defaultPlaylistName', 'autoPlayDefault', 'interruptForUserSongs', 'openSequence', 'closeSequence', 'idleEnabled', 'idleScheduleJson'],
        requests: ['songRequestCost', 'bumpCost', 'donateCost', 'donationGoal', 'donationGoalLabel', 'showSupporters', 'maxSongsPerWindow', 'rateLimitWindowMinutes'],
        audience: ['guestPassesEnabled', 'guestMaxSongsPerWindow', 'listenEnabled', 'listenMaxListeners'],
        site: ['siteName', 'fmRadioStation', 'socialMediaJson', 'mqttEnabled', 'mqttBrokerHost', 'mqttBrokerPort', 'mqttUsername', 'mqttPassword', 'mqttTopicPrefix']
    };
    // Compared as text so 5 and "5" (number inputs) or null and "" count as the same
    const changed = key => !!props.saved && FIELDS[key].some(f => String(props.cfg[f] ?? '') !== String(props.saved[f] ?? ''));

    const items = computed(() => [
        { key: 'schedule', label: 'Schedule', icon: 'calendar-days', hint: 'Season, hours, special dates', dot: changed('schedule') },
        { key: 'playback', label: 'Lights & playback', icon: 'lightbulb', hint: 'FPP, default playlist, idle', dot: changed('playback') },
        { key: 'requests', label: 'Requests & money', icon: 'gift', hint: 'Prices, goal, limits', dot: changed('requests') },
        { key: 'audience', label: 'Audience', icon: 'headphones', hint: 'Friends & family, Listen live', dot: changed('audience') },
        { key: 'site', label: 'Site & integrations', icon: 'gear', hint: 'Name, social, MQTT', dot: changed('site') },
        { key: 'reset', label: 'New season', icon: 'rotate', hint: 'Clear stats for next year' }
    ]);
    const current = computed(() => ({ schedule: ConfigSchedule, playback: ConfigPlayback, requests: ConfigRequests, audience: ConfigAudience, site: ConfigSite, reset: ConfigReset })[section.value] ?? ConfigSchedule);
</script>

<template>
    <div class="md:grid md:grid-cols-[13rem_minmax(0,1fr)] md:gap-6">
        <AdminSubNav v-model="section" :items="items" />
        <div class="min-w-0 pb-24">
            <component :is="current" :cfg="cfg" :saved-address="saved?.fppAddress ?? ''" @reload="$emit('reload')" />
        </div>
    </div>
</template>
