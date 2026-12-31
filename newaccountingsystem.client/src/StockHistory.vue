<script setup>
import { displayColumn, quantity, digits } from './numberFormat'
import { computed, reactive, ref, watch } from 'vue'
import StockDate from './StockDate.vue'
import { today } from '@internationalized/date'
import { calendar, language } from './preferences'
import { calendarDate, dateText, readDate, locales, timeZone } from './calendar'
import { t } from './locale'

const props = defineProps({ panel: Object, token: String })
const emit = defineEmits(['reload'])
const options = ref()
const submitted = ref(false)
const busy = ref(false)
const error = ref('')
const rows = ref([])
const search = ref('')
const sort = ref('')
const descending = ref(false)
const dates = ['startDate', 'endDate']
const filters = reactive({ itemIds: [], stockIds: [], transactionTypeIds: [], startDate: '', endDate: '' })
const keys = ['id', 'item', 'transactionType', 'stockUnit', 'quantity', 'warehouse', 'date', 'remarks']
const columns = computed(() => keys.map(accessorKey => displayColumn(accessorKey, t(accessorKey))))
watch(calendar, (system, previous) => {
  for (const key of dates) {
    const iso = previous ? readDate(filters[key], previous)?.toString() : today(timeZone).toString()
    filters[key] = iso ? dateText(calendarDate(iso, system)) : ''
  }
}, { immediate: true })
function movement(id, name) {
  const key = 'movement' + id
  return t(key) === key ? name : t(key)
}
const menus = computed(() => [
  { field: 'itemIds', label: t('item'), items: options.value.items },
  { field: 'stockIds', label: t('warehouse'), items: options.value.warehouses },
  { field: 'transactionTypeIds', label: t('transactionType'), items: options.value.types.map(type =>
    ({ id: type.id, name: movement(type.id, type.name) })) },
])
const results = computed(() => {
  const locale = locales[language.value]
  const collator = new Intl.Collator(locale, { numeric: true, sensitivity: 'base' })
  const day = new Intl.DateTimeFormat('sv-SE', { timeZone })
  const clock = new Intl.DateTimeFormat('en-GB', { timeZone, timeStyle: 'medium', hourCycle: 'h23' })
  const terms = search.value.trim().toLowerCase().split(/\s+/)
  const output = rows.value.map(row => {
    const instant = new Date(row.date)
    return { ...row, transactionType: movement(row.typeId, row.typeName),
      timestamp: instant.getTime(), date: dateText(calendarDate(day.format(instant), calendar.value)) + ' ' + clock.format(instant) }
  }).filter(row => {
    const text = keys.map(k => row[k]).join(' ').toLowerCase()
    return terms.every(term => text.includes(term))
  })
  const key = sort.value === 'date' ? 'timestamp' : sort.value
  if (key) output.sort((a, b) => {
    const result = key === 'quantity' ? Number(a[key]) - Number(b[key]) : collator.compare(a[key], b[key])
    return descending.value ? -result : result
  })
  return output
})
function order(key) {
  descending.value = sort.value === key && !descending.value
  sort.value = key
}
async function request(path, body) {
  const response = await fetch('/api/stock-history/' + path, body ? {
    method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': props.token },
    body: JSON.stringify(body),
  } : { cache: 'no-store' })
  if ([401, 403].includes(response.status)) emit('reload')
  const data = await response.json().catch(() => null)
  if (!response.ok || !data) throw new Error(data?.error || 'error')
  return data
}
async function load() {
  error.value = ''
  try { options.value = await request('options') }
  catch { error.value = 'error' }
}
watch(() => props.panel, load, { immediate: true })
async function run() {
  if (busy.value) return
  const startDate = readDate(filters.startDate, calendar.value)?.toString()
  const endDate = readDate(filters.endDate, calendar.value)?.toString()
  if (!startDate || !endDate || startDate > endDate) {
    error.value = 'historyDates'
    return
  }
  busy.value = true
  error.value = ''
  try {
    rows.value = await request('search', { ...filters, startDate, endDate })
    submitted.value = true
  } catch (e) { error.value = e instanceof TypeError ? 'error' : e.message }
  finally { busy.value = false }
}
</script>

<template>
  <UProgress v-if="!options && !error" :aria-label="t('loading')" />
  <UCard v-if="options" class="bg-elevated print:hidden">
    <UForm :state="filters" :disabled="busy" class="space-y-4" @submit="run">
      <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4 items-end">
        <UFormField v-for="menu in menus" :key="menu.field" :label="menu.label" :name="menu.field" class="min-w-0">
          <USelectMenu v-model="filters[menu.field]" multiple :items="menu.items" value-key="id" label-key="name"
            :placeholder="t('all')" class="w-full" :search-input="{ placeholder: t('search') }" />
        </UFormField>
        <UFormField v-for="key in dates" :key="key" :label="t(key)" :name="key" required>
          <StockDate v-model="filters[key]" :label="t(key)" />
        </UFormField>
        <UButton type="submit" block icon="i-lucide-search" :loading="busy" :label="t('search')" />
      </UPageGrid>
    </UForm>
  </UCard>
  <UAlert v-if="error" variant="soft" color="error" :title="t(error)"
    :actions="!options ? [{ label: t('retry'), onClick: load }] : []" />
  <UAlert v-else-if="options && !submitted && !busy" variant="soft" color="neutral" icon="i-lucide-history" :title="t('historyPrompt')" />
  <UCard v-if="submitted && !error" class="min-w-0 overflow-hidden bg-elevated"
    :ui="{ header: 'flex flex-wrap items-center justify-between gap-3 print:hidden', body: 'p-0 sm:p-0' }">
    <template #header>
      <UBadge variant="subtle" :label="t('records') + ' · ' + digits(results.length)" />
      <UInput v-model="search" :placeholder="t('historySearch')" :aria-label="t('historySearch')" dir="auto"
        icon="i-lucide-search" class="w-full sm:w-64" />
      <UFieldGroup class="w-full md:hidden">
        <USelect :model-value="sort || undefined" :items="keys.map(value => ({ value, label: t(value) }))"
          class="grow" :placeholder="t('sortBy')" :aria-label="t('sortBy')" @update:model-value="order" />
        <UButton color="neutral" variant="outline" :disabled="!sort" :label="t(descending ? 'descending' : 'ascending')" @click="order(sort)" />
      </UFieldGroup>
    </template>
    <UPageList v-if="results.length" divide class="md:hidden print:hidden">
      <UPageCard v-for="row in results" :key="row.id" variant="naked" class="p-4 break-words"
        :title="row.item" :description="row.remarks" :ui="{ footer: 'flex flex-wrap gap-2' }">
        <template #footer>
          <UBadge color="neutral" variant="soft" :label="'#' + digits(row.id)" />
          <UBadge variant="subtle" :label="row.transactionType" />
          <UBadge color="neutral" variant="subtle" :label="quantity(row.quantity) + ' ' + row.stockUnit" />
          <UBadge color="neutral" variant="soft" icon="i-lucide-warehouse" :label="row.warehouse" class="whitespace-normal" />
          <UBadge color="neutral" variant="soft" dir="ltr" :label="digits(row.date)" />
        </template>
      </UPageCard>
    </UPageList>
    <UTable :class="results.length ? 'hidden md:block print:block' : ''" :data="results" :columns="columns"
      :loading="busy" :empty="t('empty')" :ui="{ th: 'text-start bg-muted', td: 'text-start max-w-64 whitespace-normal break-words' }">
      <template v-for="key in keys" :key="key" #[`${key}-header`]>
        <UButton variant="ghost" :color="sort === key ? 'primary' : 'neutral'" :label="t(key)" class="-ms-2"
          :trailing-icon="sort !== key ? 'i-lucide-arrow-up-down' : descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'"
          @click="order(key)" />
      </template>
      <template #date-cell="{ row }">
        <UBadge dir="ltr" variant="soft" color="neutral" class="tabular-nums" :label="digits(row.original.date)" />
      </template>
      <template #transactionType-cell="{ row }">
        <UBadge variant="subtle" :label="row.original.transactionType" />
      </template>
    </UTable>
  </UCard>
</template>
