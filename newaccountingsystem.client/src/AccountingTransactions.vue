<script setup>
import { displayColumn, money, digits } from './numberFormat'
import { computed, reactive, ref, watch } from 'vue'
import TransactionEditor from './TransactionEditor.vue'
import StockDate from './StockDate.vue'
import { today } from '@internationalized/date'
import { calendar, language } from './preferences'
import { calendarDate, dateText, readDate, locales, timeZone } from './calendar'
import { t } from './locale'

const props = defineProps({ panel: Object, token: String })
const emit = defineEmits(['reload'])
const options = ref()
const editing = ref(false)
const documentUrl = ref('')
const amounts = ['credit', 'debit', 'balance']
const busy = ref(false)
const error = ref('')
const rows = ref([])
const search = ref('')
const sort = ref('')
const descending = ref(false)
const dates = ['startDate', 'endDate']
const filters = reactive({ accountId: 0, currencyId: 0, startDate: '', endDate: '' })
const keys = ['date', 'account', 'referencedAccount', 'currency', 'transactionType', ...amounts, 'remarks', 'document']
const columns = computed(() => keys.map(accessorKey => displayColumn(accessorKey, t(accessorKey))))
watch(calendar, (system, previous) => {
  for (const key of dates) {
    const iso = previous ? readDate(filters[key], previous)?.toString() : today(timeZone).toString()
    filters[key] = iso ? dateText(calendarDate(iso, system)) : ''
  }
}, { immediate: true })
const accounts = computed(() => (options.value?.accounts || []).map(a => ({
  ...a, label: [a.name, a.code, t('type' + a.type)].join(' - '),
})))
const menus = computed(() => [
  { field: 'accountId', label: t('account'), items: accounts.value },
  { field: 'currencyId', label: t('currency'), items: options.value.currencies.map(c => ({ ...c, label: c.name })) },
])
const results = computed(() => {
  const locale = locales[language.value]
  const collator = new Intl.Collator(locale, { numeric: true, sensitivity: 'base' })
  const day = new Intl.DateTimeFormat('sv-SE', { timeZone })
  const clock = new Intl.DateTimeFormat('en-GB', { timeZone, timeStyle: 'short', hourCycle: 'h23' })
  const terms = search.value.trim().toLowerCase().split(/\s+/)
  const output = rows.value.map(row => {
    const instant = new Date(row.date)
    return { ...row, transactionType: row.type <= 16 && row.type > 0 ? t('entry' + row.type) : row.typeName,
      timestamp: instant.getTime(), date: dateText(calendarDate(day.format(instant), calendar.value)) + ' ' + clock.format(instant) }
  }).filter(row => {
    const text = keys.map(k => row[k]).join(' ').toLowerCase()
    return terms.every(term => text.includes(term))
  })
  const key = sort.value === 'date' ? 'timestamp' : sort.value
  if (key) output.sort((a, b) => {
    const result = amounts.includes(key) ? Number(a[key]) - Number(b[key]) : collator.compare(a[key], b[key])
    return descending.value ? -result : result
  })
  return output
})
function order(key) {
  descending.value = sort.value === key && !descending.value
  sort.value = key
}

async function get(path) {
  const response = await fetch('/api/transactions' + path)
  if ([401, 403].includes(response.status)) emit('reload')
  if (!response.ok) throw new Error()
  return response.json()
}
async function run(refresh = false) {
  const [start, end] = dates.map(key => readDate(filters[key], calendar.value)?.toString())
  if (!start || !end || start > end) {
    error.value = 'historyDates'
    return
  }
  busy.value = true
  error.value = ''
  try {
    if (refresh || !options.value) options.value = await get('/options')
    rows.value = await get('?' + new URLSearchParams({ start, end, accountId: filters.accountId, currencyId: filters.currencyId }))
  } catch { error.value = 'error' }
  finally { busy.value = false }
}
watch(() => props.panel, () => run(true), { immediate: true })
</script>

<template>
  <TransactionEditor v-if="editing && panel.canPostTransactions" :accounts="accounts" :currencies="options.currencies"
    :token="token" @reload="emit('reload')" @close="editing = false" @saved="editing = false; run(true)" />
  <UCard v-if="options && !editing" class="bg-elevated">
    <UForm :state="filters" :disabled="busy" @submit="run()">
      <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4 items-end">
        <UFormField v-for="menu in menus" :key="menu.field" :name="menu.field" :label="menu.label">
          <USelectMenu v-model="filters[menu.field]" :items="[{ id: 0, label: t('all') }, ...menu.items]"
            value-key="id" class="w-full" :search-input="{ placeholder: t('search'), dir: 'auto' }" />
        </UFormField>
        <UFormField v-for="key in dates" :key="key" :label="t(key)" :name="key" required>
          <StockDate v-model="filters[key]" :label="t(key)" />
        </UFormField>
        <UButton type="submit" block color="neutral" variant="outline" icon="i-lucide-search" :loading="busy" :label="t('search')" />
        <UButton v-if="panel.canPostTransactions" block icon="i-lucide-plus" :label="t('newTransaction')" @click="editing = true" />
      </UPageGrid>
    </UForm>
  </UCard>
  <UAlert v-if="error && !editing" color="error" variant="soft" :title="t(error)"
    :actions="error === 'error' ? [{ label: t('retry'), onClick: () => run(true) }] : []" />
  <UCard v-if="!editing && !error" class="min-w-0 overflow-hidden bg-elevated"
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
        :title="row.account" :description="row.remarks" :ui="{ footer: 'flex flex-wrap gap-2' }">
        <template #footer>
          <UBadge color="neutral" variant="soft" :label="'#' + digits(row.id)" />
          <UBadge variant="subtle" :label="row.transactionType" />
          <UBadge variant="outline" :label="t('referencedAccount') + ' · ' + row.referencedAccount" />
          <UBadge v-for="key in amounts" :key="key" color="neutral" variant="subtle" :label="t(key) + ' ' + money(row[key]) + ' ' + row.currency" />
          <UButton v-if="row.document" size="xs" variant="link" :label="t('document')" @click="documentUrl = row.document" />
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
      <template #document-cell="{ row }">
        <UButton v-if="row.original.document" :avatar="{ src: row.original.document }" variant="ghost"
          :aria-label="t('document')" @click="documentUrl = row.original.document" />
        <UIcon v-else name="i-lucide-minus" class="text-muted" />
      </template>
    </UTable>
  </UCard>
  <UModal :open="!!documentUrl" :title="t('document')" @update:open="open => !open && (documentUrl = '')">
    <template #body>
      <UAvatar :src="documentUrl" :alt="t('document')" class="size-full rounded-md" :ui="{ image: 'object-contain max-h-[70vh]' }" />
    </template>
  </UModal>
</template>


