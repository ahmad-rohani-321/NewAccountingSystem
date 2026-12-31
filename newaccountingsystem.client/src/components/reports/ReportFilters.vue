<script setup>
import { t } from '../../locale'
import StockDate from '../../StockDate.vue'

defineProps({ menus: Array, periods: Array, dateFields: Array, note: String, report: String, busy: Boolean,
  credit: Boolean, accounts: Boolean, filters: { type: Object, required: true } })
const emit = defineEmits(['run', 'change'])
const change = (key, value) => emit('change', key, value)
</script>

<template>
  <UCard class="bg-elevated min-w-0">
    <UForm :disabled="busy" :state="filters" @submit="emit('run')">
      <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-4 items-end">
        <UFormField v-if="report === 'activity'" :label="t('search')">
          <UInput :model-value="filters.search" type="search" dir="auto" class="w-full" maxlength="120"
            @update:model-value="change('search', $event)" />
        </UFormField>
        <UFormField v-for="menu in menus" :key="menu.key" :name="menu.key" :label="menu.label" :required="menu.required">
          <USelectMenu :model-value="filters[menu.key]" :items="menu.values" value-key="id" label-key="name"
            :search-input="{ placeholder: t('search'), dir: 'auto' }" class="w-full" @update:model-value="change(menu.key, $event)" />
        </UFormField>
        <UFormField v-if="credit || report === 'ItemTradeHistory'" name="documentType" :label="t('transactionType')">
          <USelect :model-value="filters.documentType" class="w-full" @update:model-value="change('documentType', $event)" :items="[
            { value: 'all', label: t('all') }, { value: 'purchase', label: t('entry6') }, { value: 'sale', label: t('entry5') },
          ]" />
        </UFormField>
        <UFormField v-if="!accounts" name="period" :label="t('reportPeriod')">
          <USelect :model-value="filters.period" :items="periods" class="w-full" @update:model-value="change('period', $event)" />
        </UFormField>
        <UFormField v-for="key in dateFields" :key="key" :name="key" :label="t(filters.period === 'date' ? 'date' : key)" required>
          <StockDate :model-value="filters[key]" :label="t(key)" @update:model-value="change(key, $event)" />
        </UFormField>
        <UButton type="submit" block icon="i-lucide-search" :loading="busy" :label="t('search')" />
      </UPageGrid>
    </UForm>
    <template v-if="note" #footer>
      <UPageCard variant="naked" icon="i-lucide-info" :description="t(note)" />
    </template>
  </UCard>
</template>
