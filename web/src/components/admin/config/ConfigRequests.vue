<script setup>
    // Prices, the season fundraising goal, the supporters list and how often people can request.
    import CfgCard from './CfgCard.vue';
    import CfgField from './CfgField.vue';
    import CfgToggle from './CfgToggle.vue';
    import MoneyInput from './MoneyInput.vue';

    const props = defineProps({ cfg: { type: Object, required: true } });
    const cfg = props.cfg;
</script>

<template>
    <div class="flex flex-col gap-5">
        <CfgCard title="Prices" desc="Charged through Stripe. The minimum Stripe allows is $0.50.">
            <div class="grid gap-4 sm:grid-cols-3">
                <CfgField label="Song request" hint="Adds a song to the queue."><MoneyInput v-model="cfg.songRequestCost" :min="0.5" label="Song request price" /></CfgField>
                <CfgField label="Boost" hint="Moves a queued song up one spot."><MoneyInput v-model="cfg.bumpCost" :min="0.5" label="Boost price" /></CfgField>
                <CfgField label="Smallest donation" hint="For &quot;Just because&quot; donations."><MoneyInput v-model="cfg.donateCost" :min="0.5" label="Smallest donation" /></CfgField>
            </div>
        </CfgCard>

        <CfgCard title="Fundraising" desc="A goal shown on the home page as a string of lights that fills up. Every request, boost and donation this season counts.">
            <div class="grid gap-4 sm:grid-cols-[10rem_1fr]">
                <CfgField label="Goal" hint="0 hides it."><MoneyInput v-model="cfg.donationGoal" :step="1" label="Goal" /></CfgField>
                <CfgField label="What it's for"><input type="text" maxlength="120" v-model="cfg.donationGoalLabel" class="ctl w-full" placeholder="Help us add 2,000 new lights next year" /></CfgField>
            </div>
            <div class="mt-5 border-t border-gray-800 pt-4">
                <CfgToggle v-model="cfg.showSupporters" label="Public supporters list">
                    Everyone can see this season's requests, boosts and donations with amounts. Names are anonymous unless the visitor adds one, and you can hide any name in Reports.
                </CfgToggle>
            </div>
        </CfgCard>

        <CfgCard title="Request limits" desc="Stops one phone from filling the whole queue.">
            <p class="flex flex-wrap items-center gap-x-2 gap-y-2 text-sm text-gray-200">
                Each visitor can request up to
                <input type="number" min="1" max="50" v-model.number="cfg.maxSongsPerWindow" class="ctl ctl-sm w-16 text-center" aria-label="Songs per visitor" />
                song{{ cfg.maxSongsPerWindow == 1 ? '' : 's' }} every
                <input type="number" min="1" max="1440" v-model.number="cfg.rateLimitWindowMinutes" class="ctl ctl-sm w-20 text-center" aria-label="Minutes" />
                minutes.
            </p>
        </CfgCard>
    </div>
</template>
