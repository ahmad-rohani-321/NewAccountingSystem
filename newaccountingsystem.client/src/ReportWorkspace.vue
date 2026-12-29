<script setup>
import { computed, onUnmounted, reactive, ref, watch } from 'vue'
import { today } from '@internationalized/date'
import { calendarDate, dateText, readDate, timeZone } from './calendar'
import { language, calendar } from './preferences'
import { localized, t } from './locale'
import StockDate from './StockDate.vue'
import ReportTable from './ReportTable.vue'
import ReportDashboard from './ReportDashboard.vue'
import ReportBalanceSheet from './ReportBalanceSheet.vue'

const props = defineProps({ report: String, panel: Object })
const emit = defineEmits(['reload'])
const name = props.report
const sheet = name === 'BalanceSheet'
const accounts = name === 'AccountBalancesDashboard'
const operational = !sheet && !name.endsWith('Dashboard')
const credit = name === 'CreditTrades'
const note = {
  AccountStatement: 'reportOpenNote', CreditTrades: 'reportOpenNote', WarehouseActivity: 'reportWarehouseNote',
  PaymentRegister: 'reportPaymentNote', ItemTradeHistory: 'reportTradeNote',
}[name]
const endpoint = '/api/reports/Get'
const options = ref({})
const data = ref()
const busy = ref(false)
const error = ref('')
const excel = ref('')
const dates = ['startDate', 'endDate']
const filters = reactive({
  period: sheet ? 'today' : credit ? 'all' : 'month', startDate: '', endDate: '',
  warehouseId: 0, itemId: 0, accountId: 0, accountTypeId: 0, currencyId: 0, documentType: 'all',
})
watch(calendar, (current, previous) => {
  for (const key of dates) {
    const iso = previous ? readDate(filters[key], previous)?.toString() : today(timeZone).toString()
    filters[key] = iso ? dateText(calendarDate(iso, current)) : ''
  }
}, { immediate: true })
const periods = computed(() => Object.entries({
  ...(credit ? { all: 'reportAll' } : {}), today: 'today', week: 'reportWeek', month: 'reportMonth',
  sixMonths: 'reportSix', year: 'reportYear', ...(sheet ? { date: 'reportDate' } : {}), custom: 'reportCustom',
}).map(([value, label]) => ({ value, label: localized(label, language.value, name) })))
const dateFields = computed(() => filters.period === 'custom' ? dates : filters.period === 'date' ? ['endDate'] : [])
const menus = computed(() => {
  const o = options.value
  const fields = []
  function add(key, label, values, required = false) {
    if (!values) return
    fields.push({ key, label: t(label), required, values: [
      { id: 0, name: t(required ? label : sheet ? 'mainCurrency' : 'all') }, ...values,
    ] })
  }
  if (accounts) {
    add('accountTypeId', 'accountType', (o.accountTypes || []).map(x => ({ id: x.id, name: t('type' + x.id) })))
    add('accountId', 'account', (o.accounts || []).filter(x => !filters.accountTypeId || filters.accountTypeId === x.accountTypeID)
      .map(x => ({ id: x.id, name: x.name + ' (' + x.code + ')' })))
  } else if (sheet) {
    add('currencyId', 'currency', (o.currencies || []).map(x => ({ id: x.id, name: x.currencyName })))
  } else if (operational) {
    add('warehouseId', 'warehouse', o.warehouses, name === 'StockCard')
    add('itemId', 'item', o.items, name === 'StockCard')
    add('accountId', 'account', o.accounts, name === 'AccountStatement')
    add('currencyId', 'currency', o.currencies)
  }
  return fields
})
let controller
onUnmounted(() => controller?.abort())
async function get(path, signal) {
  const response = await fetch(endpoint + path, { signal })
  if ([401, 403].includes(response.status)) emit('reload')
  if (!response.ok) {
    const message = await response.text()
    throw new Error(t(message) === message ? 'error' : message)
  }
  return response.json()
}
async function run(init = false) {
  controller?.abort()
  controller = new AbortController()
  const { signal } = controller
  busy.value = true
  error.value = ''
  data.value = null
  try {
    if (operational && (init || !Object.keys(options.value).length)) {
      const choices = await get('OperationalReportFilters/' + name, signal)
      if (signal.aborted) return
      options.value = choices
    }
    if (menus.value.some(m => m.required && !filters[m.key])) {
      if (!init) error.value = 'reportRequired'
      return
    }
    const query = new URLSearchParams()
    if (!accounts) query.set('period', filters.period)
    for (const { key } of menus.value) if (filters[key]) query.set(key, filters[key])
    if (credit || name === 'ItemTradeHistory') query.set('documentType', filters.documentType)
    for (const key of dateFields.value) {
      const date = readDate(filters[key], calendar.value)
      if (!date) throw new Error('historyDates')
      query.set(key, date.toString())
    }
    if (query.has('startDate') && query.get('startDate') > query.get('endDate')) throw new Error('historyDates')
    if (sheet) query.set('lang', language.value)
    const result = await get((operational ? 'OperationalReport/' : '') + name + '?' + query, signal)
    if (signal.aborted) return
    if (accounts) options.value = { accounts: result.accounts, accountTypes: result.accountTypes }
    if (sheet) {
      options.value = { currencies: result.currencies }
      filters.currencyId = result.currency.id
      query.set('currencyId', result.currency.id)
      query.set('excel', 'true')
      excel.value = endpoint + name + '?' + query
    }
    data.value = result
  } catch (e) {
    if (!signal.aborted) error.value = t(e.message) === e.message ? 'error' : e.message
  } finally { if (!signal.aborted) busy.value = false }
}
function change(key, value) {
  filters[key] = value
  if (key === 'accountTypeId') filters.accountId = 0
  if (!operational && (sheet || filters.period !== 'custom')) run()
}
watch(() => props.panel, () => run(true), { immediate: true })
watch(language, () => { if (sheet) run() })
watch(() => [filters.startDate, filters.endDate], (_, __, cleanup) => {
  if (!sheet || !dateFields.value.length) return
  const timer = setTimeout(() => run(), 300)
  cleanup(() => clearTimeout(timer))
})
</script>

<template>
  <UCard class="bg-elevated min-w-0">
    <UForm :state="filters" @submit="run()">
      <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 xl:grid-cols-4 gap-4 items-end">
        <UFormField v-for="menu in menus" :key="menu.key" :name="menu.key" :label="menu.label" :required="menu.required">
          <USelectMenu :model-value="filters[menu.key]" :items="menu.values" value-key="id" label-key="name"
            :search-input="{ placeholder: t('search'), dir: 'auto' }" class="w-full" @update:model-value="change(menu.key, $event)" />
        </UFormField>
        <UFormField v-if="credit || report === 'ItemTradeHistory'" name="documentType" :label="t('transactionType')">
          <USelect v-model="filters.documentType" class="w-full" :items="[
            { value: 'all', label: t('all') }, { value: 'purchase', label: t('entry6') }, { value: 'sale', label: t('entry5') },
          ]" />
        </UFormField>
        <UFormField v-if="!accounts" name="period" :label="t('reportPeriod')">
          <USelect :model-value="filters.period" :items="periods" class="w-full" @update:model-value="change('period', $event)" />
        </UFormField>
        <UFormField v-for="key in dateFields" :key="key" :name="key" :label="t(filters.period === 'date' ? 'date' : key)" required>
          <StockDate v-model="filters[key]" :label="t(key)" />
        </UFormField>
        <UButton type="submit" block icon="i-lucide-search" :loading="busy" :label="t('search')" />
      </UPageGrid>
    </UForm>
    <template v-if="note" #footer>
      <UPageCard variant="naked" icon="i-lucide-info" :description="t(note)" />
    </template>
  </UCard>
  <UAlert v-if="error" color="error" variant="soft" :title="t(error)"
    :actions="error === 'error' ? [{ label: t('retry'), onClick: () => run(true) }] : []" />
  <UProgress v-else-if="busy" />
  <template v-else-if="data">
    <ReportBalanceSheet v-if="sheet" :data="data" :excel="excel" />
    <ReportDashboard v-else-if="!operational" :data="data" :report="report" />
    <ReportTable v-for="table in data.tables" v-else :key="table.title" v-bind="table" />
  </template>
  <UAlert v-else color="neutral" variant="soft" icon="i-lucide-list-filter" :title="t('reportRequired')" />
</template>
