<script setup>
import { computed, ref } from 'vue'
import { t } from '../../locale'
import { formatCell } from './document'

const props = defineProps({ table: Object })
const open = ref(!props.table.collapsible)
const headers = computed(() => props.table.headers.map((header, i) => ({ accessorKey: 'c' + i, header })))
const data = computed(() => [...props.table.rows, ...props.table.totals].map((row, index) => ({
  ...Object.fromEntries(row.map((value, i) => ['c' + i, formatCell(value, props.table.kinds[i])])), total: index >= props.table.rows.length,
})))
</script>

<template>
  <UCard class="min-w-0 report-table" :ui="{ body: 'p-0 sm:p-0', header: 'flex justify-between items-center gap-2' }">
    <template #header>
      <UButton v-if="table.collapsible" variant="ghost" class="text-start whitespace-normal" :aria-expanded="open"
        :icon="open ? 'i-lucide-chevron-up' : 'i-lucide-chevron-down'" @click="open = !open"
        :label="table.title + ' · ' + formatCell(table.totals[0].at(table.headers.length === 4 ? 2 : 1))" />
      <UPageCard v-else variant="naked" :title="table.title" />
      <UBadge color="neutral" variant="soft" :label="formatCell(table.rows.length, 'count')" />
    </template>
    <UPageList v-if="open && table.headers.length > 4" class="sm:hidden print:hidden" divide>
      <UPageCard v-for="(row, i) in data" :key="i" variant="naked" class="p-4" :class="{ 'bg-primary/10': row.total }">
        <UPageGrid class="grid-cols-2 gap-3">
          <UPageCard v-for="col in headers" :key="col.accessorKey" variant="naked" class="break-words"
            :title="row[col.accessorKey]" :description="col.header" :ui="{ title: 'text-sm', description: 'text-xs' }" />
        </UPageGrid>
      </UPageCard>
    </UPageList>
    <UTable :columns="headers" :data="data" :empty="t('empty')" :class="!open ? 'hidden print:block' : table.headers.length > 4 && data.length ? 'hidden sm:block print:block' : ''"
      :meta="{ class: { tr: row => row.original.total ? 'bg-primary/10! font-semibold' : '' } }"
      :ui="{ th: 'text-start bg-muted whitespace-normal text-[10pt]', tr: 'even:bg-muted/40', td: 'text-start tabular-nums whitespace-normal break-words p-2 text-[10pt]' }" />
  </UCard>
</template>
