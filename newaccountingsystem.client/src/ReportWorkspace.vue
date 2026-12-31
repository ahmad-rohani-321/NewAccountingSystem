<script setup>
import { computed, onUnmounted, reactive, ref, watch } from 'vue'
import { today } from '@internationalized/date'
import { calendarDate, dateText, readDate, timeZone } from './calendar'
import { language, calendar } from './preferences'
import { localized, t } from './locale'
import ReportFilters from './components/reports/ReportFilters.vue'
import ReportLayout from './components/reports/ReportLayout.vue'
import { makeDocument } from './components/reports/document'

const props = defineProps({ report: String, panel: Object })
const emit = defineEmits(['reload'])
const name = props.report
const sheet = name === 'BalanceSheet'
const accounts = name === 'AccountBalancesDashboard'
const operational = !sheet && !name.endsWith('Dashboard')
const activity = name === 'activity'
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
const applied = ref()
const documentModel = computed(() => data.value && makeDocument(name, data.value, props.panel, applied.value))
const dates = ['startDate', 'endDate']
const filters = reactive({
  period: sheet ? 'today' : credit || activity ? 'all' : 'month', startDate: '', endDate: '',
  search: '', categoryId: 0, warehouseId: 0, itemId: 0, accountId: 0, accountTypeId: 0, currencyId: 0, documentType: 'all',
})
watch(calendar, (current, previous) => {
  for (const key of dates) {
    const iso = previous ? readDate(filters[key], previous)?.toString() : today(timeZone).toString()
    filters[key] = iso ? dateText(calendarDate(iso, current)) : ''
  }
}, { immediate: true })
const periods = computed(() => Object.entries({
  ...(credit ? { all: 'reportAll' } : activity ? { all: 'all' } : {}), today: 'today', week: 'reportWeek', month: 'reportMonth',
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
    add('currencyId', 'currency', (o.currencies || []).map(x => ({ id: x.id, name: x.currencyName })))
  } else if (sheet) {
    add('currencyId', 'currency', (o.currencies || []).map(x => ({ id: x.id, name: x.currencyName })))
  } else if (operational) {
    add('warehouseId', 'warehouse', o.warehouses, name === 'StockCard')
    add('categoryId', 'category', o.categories)
    add('itemId', 'item', o.items?.filter(x => !filters.categoryId || x.categoryId === filters.categoryId), name === 'StockCard')
    add('accountId', 'account', o.accounts, name === 'AccountStatement')
    add('currencyId', 'currency', o.currencies)
  } else {
    add('accountId', name === 'SalesDashboard' ? 'customer' : 'supplier', o.accounts)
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
    if (operational && !activity && (init || !Object.keys(options.value).length)) {
      const choices = await get('OperationalReportFilters/' + name, signal)
      if (signal.aborted) return
      options.value = choices
    }
    if (menus.value.some(m => m.required && !filters[m.key])) {
      if (!init) error.value = 'reportRequired'
      return
    }
    const query = new URLSearchParams()
    if (activity && filters.search.trim()) query.set('search', filters.search.trim())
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
    if (!operational) options.value = result
    if (sheet) filters.currencyId = result.currency.id
    const labels = menus.value.filter(m => filters[m.key]).map(m =>
      m.label + ' · ' + m.values.find(v => v.id === filters[m.key])?.name)
    if (query.has('documentType') && filters.documentType !== 'all')
      labels.push(t(filters.documentType === 'sale' ? 'entry5' : 'entry6'))
    if (activity) {
      labels.push(t(props.panel.grants.includes('allRecords') ? 'all' : 'own'))
      if (query.has('search')) labels.push(t('search') + ' · ' + query.get('search'))
    }
    if (credit && filters.period === 'all') labels.push(t('reportAll'))
    applied.value = { time: new Date(), reference: name + '-' + Date.now().toString(36).toUpperCase(),
      filters: labels, currencyId: filters.currencyId }
    data.value = result
  } catch (e) {
    if (!signal.aborted) error.value = t(e.message) === e.message ? 'error' : e.message
  } finally { if (!signal.aborted) busy.value = false }
}
function change(key, value) {
  filters[key] = value
  if (dates.includes(key)) return
  if (key === 'categoryId') filters.itemId = 0
  if (key === 'accountTypeId') filters.accountId = 0
  if (!operational && (sheet || filters.period !== 'custom')) run()
}
watch(() => props.panel, () => run(true), { immediate: true })
watch(language, () => run(true))
watch(() => [filters.startDate, filters.endDate], (_, __, cleanup) => {
  if (!sheet || !dateFields.value.length) return
  const timer = setTimeout(() => run(), 300)
  cleanup(() => clearTimeout(timer))
})
</script>

<template>
  <ReportFilters :filters="filters" :menus="menus" :periods="periods" :date-fields="dateFields" :note="note"
    :report="name" :busy="busy" :credit="credit" :accounts="accounts" @change="change" @run="run()" />
  <UAlert v-if="error" color="error" variant="soft" :title="t(error)"
    :actions="error === 'error' ? [{ label: t('retry'), onClick: () => run(true) }] : []" />
  <UProgress v-else-if="busy" />
  <ReportLayout v-else-if="documentModel" :model="documentModel" />
  <UAlert v-else color="neutral" variant="soft" icon="i-lucide-list-filter" :title="t('reportRequired')" />
</template>
