<script setup>
import { computed } from 'vue'
import { localized, t } from './locale'
import { language } from './preferences'
import { reportDate, reportNumber } from './reportFormat'

const props = defineProps({ title: String, columns: Array, rows: Array, context: String })
const heading = key => localized(key, language.value, props.title === 'journalActivity' ? undefined : props.context)
const headers = computed(() => props.columns.map((key, i) => ({ accessorKey: 'c' + i, header: heading(key) })))
function cell(key, value) {
  if (value == null) return '—'
  if (key === 'date') return reportDate(value)
  if (key === 'number') return String(value)
  if (key === 'transactionType' || key === 'purchaseStatus') return t(value)
  return typeof value === 'number' ? reportNumber(value) : value
}
const data = computed(() => props.rows.map(row => Object.fromEntries(
  props.columns.map((key, i) => ['c' + i, cell(key, row[i])]),
)))
</script>

<template>
  <UCard class="min-w-0 overflow-hidden bg-elevated" :ui="{ body: 'p-0 sm:p-0', header: 'flex justify-between items-center gap-2' }">
    <template v-if="title" #header>
      <UPageCard variant="naked" :title="heading(title)" />
      <UBadge color="neutral" variant="soft" :label="reportNumber(rows.length)" />
    </template>
    <UPageList v-if="columns.length > 4 && data.length" class="sm:hidden print:hidden" divide>
      <UPageCard v-for="(row, i) in data" :key="i" variant="naked" class="p-4">
        <UPageGrid class="grid-cols-2 gap-3">
          <UPageCard v-for="col in headers" :key="col.accessorKey" variant="naked" class="break-words"
            :title="String(row[col.accessorKey])" :description="col.header" :ui="{ title: 'text-sm', description: 'text-xs' }" />
        </UPageGrid>
      </UPageCard>
    </UPageList>
    <UTable :columns="headers" :data="data" :empty="t('empty')" :class="columns.length > 4 && data.length ? 'hidden sm:block print:block' : ''"
      :ui="{ th: 'text-start bg-muted whitespace-normal', td: 'text-start tabular-nums whitespace-normal break-words' }" />
  </UCard>
</template>
