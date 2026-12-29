<script setup>
import { computed, nextTick, ref } from 'vue'
import { t } from './locale'
import { reportDate, reportNumber as number } from './reportFormat'
import { sum, remaining } from './purchaseAmounts'
import ReportTable from './ReportTable.vue'
import ReportChart from './ReportChart.vue'

const props = defineProps({ data: Object, excel: String })
const sections = ['assets', 'liabilities', 'equity']
const printing = ref(false)
const expanded = ref({})
const snapshots = computed(() => props.data.opening ? ['opening', 'closing'] : ['closing'])
const title = key => t(key === 'opening' ? 'reportOpening' : 'reportClosing')
const difference = (end, start) => Number(remaining(end, start))
const grouped = computed(() => sections.map(section => {
  const groups = new Map()
  for (const key of ['closing', 'opening']) {
    for (const row of props.data[key]?.rows || []) {
      if (row.section !== section) continue
      if (!groups.has(row.group)) groups.set(row.group, new Map())
      const accounts = groups.get(row.group)
      const id = JSON.stringify([row.name, row.code])
      if (!accounts.has(id)) accounts.set(id, { label: [row.code, row.name].filter(Boolean).join(' · '), opening: 0, closing: 0 })
      const account = accounts.get(id)
      account[key] = Number(sum([account[key], row.amount]))
    }
  }
  return { section, groups: Array.from(groups, ([name, accounts]) => {
    const values = [...accounts.values()]
    const total = key => Number(sum(values.map(row => row[key])))
    const opening = total('opening')
    const closing = total('closing')
    const comparison = (label, start, end) => props.data.opening
      ? [label, start, end, difference(end, start)] : [label, end]
    return { name, id: JSON.stringify([section, name]), label: t(section) + ' · ' + name, opening, closing,
      rows: [...values.map(row => comparison(row.label, row.opening, row.closing)), comparison(t('totalAmount'), opening, closing)] }
  }) }
}))
const columns = computed(() => props.data.opening ? ['account', 'reportOpening', 'reportClosing', 'reportChange'] : ['account', 'reportClosing'])
async function printSheet() {
  printing.value = true
  try {
    await nextTick()
    await document.fonts.ready
    window.print()
  } finally { printing.value = false }
}
</script>

<template>
  <UPageList class="balance-report gap-4 min-w-0">
    <UPageCard variant="naked" :title="t('BalanceSheet') + ' · ' + data.currency.currencyName"
      :description="snapshots.map(key => title(key) + ' ' + reportDate(data[key].date)).join(' · ')" :ui="{ footer: 'flex flex-wrap gap-2 print:hidden' }">
      <template #footer>
        <UButton icon="i-lucide-printer" :label="t('reportPrint')" @click="printSheet" />
        <UButton :to="excel" external download variant="outline" icon="i-lucide-file-spreadsheet" :label="t('reportExcel')" />
      </template>
    </UPageCard>
    <template v-for="key in snapshots" :key="key">
      <UAlert variant="soft" :color="data[key].difference ? 'error' : data[key].warnings.length ? 'warning' : 'success'"
        :title="title(key) + ' · ' + t('difference') + ' ' + number(data[key].difference)"
        :description="t('assets') + ' ' + number(data[key].assets) + ' = ' + t('liabilities') + ' ' + number(data[key].liabilities) + ' + ' + t('equity') + ' ' + number(data[key].equity)" />
      <UAlert v-for="warning in data[key].warnings" :key="warning" color="warning" variant="subtle"
        icon="i-lucide-triangle-alert" :title="title(key)" :description="warning" />
    </template>
    <UPageGrid class="grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-3">
      <UPageCard v-for="key in [...sections, 'liabilitiesAndEquity']" :key="key" :title="t(key)"
        :description="number(data.closing[key])" :ui="{ description: 'text-xl font-semibold tabular-nums text-highlighted break-words' }">
        <template v-if="data.opening" #footer>
          <UBadge variant="soft" class="whitespace-normal" :label="title('opening') + ' ' + number(data.opening[key]) + ' · ' +
            t('reportChange') + ' ' + number(difference(data.closing[key], data.opening[key]))" />
        </template>
      </UPageCard>
    </UPageGrid>
    <ReportChart title="sectionComparison" :rows="grouped.flatMap(section => section.groups)"
      :categories="snapshots.map(key => ({ key, label: title(key) }))" class="print:hidden" />
    <UCard v-for="{ section, groups } in grouped" :key="section" :ui="{ body: 'space-y-2' }">
      <template #header>
        <UPageCard variant="naked" :title="t(section) + ' · ' + number(data.closing[section])" />
      </template>
      <UAlert v-if="!groups.length" color="neutral" variant="soft" :title="t('empty')" />
      <UPageList v-for="group in groups" :key="group.id" class="gap-2">
        <UButton block class="justify-between whitespace-normal text-start" color="neutral" variant="subtle"
          :label="group.name + ' · ' + number(group.closing)" :aria-expanded="!!expanded[group.id]"
          :trailing-icon="expanded[group.id] ? 'i-lucide-chevron-up' : 'i-lucide-chevron-down'"
          @click="expanded[group.id] = !expanded[group.id]" />
        <ReportTable v-if="printing || expanded[group.id]" :columns="columns" :rows="group.rows" />
      </UPageList>
    </UCard>
  </UPageList>
</template>

<style>
@media print {
  body:has(.balance-report) *:not(:has(.balance-report), .balance-report, .balance-report *) { display: none !important; }
  body:has(.balance-report) *:has(.balance-report) { display: block !important; position: static !important; overflow: visible !important; height: auto !important; padding: 0 !important; }
  .balance-report, .balance-report * { background: white !important; color: black !important; overflow: visible !important; }
  .balance-report tr { break-inside: avoid; }
}
</style>
