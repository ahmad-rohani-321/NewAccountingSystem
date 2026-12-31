<script setup>

import { useNumericField, money, digits, displayColumn, displayValue } from './numberFormat'
import { computed, nextTick, reactive, ref, watch } from 'vue'
import { useToast } from '#imports'
import { today } from '@internationalized/date'
import { calendar, language } from './preferences'
import { calendarDate, dateText, readDate, locales, timeZone } from './calendar'
import { t as translate } from './locale'
import SaleInvoice from './SaleInvoice.vue'
import { decimal, validAmount } from './accountAmounts'
import { remaining } from './purchaseAmounts'
import { amountWords } from './amountWords'
import StockDate from './StockDate.vue'
import PurchaseEditor from './PurchaseEditor.vue'
import PurchaseBalance from './PurchaseBalance.vue'

const numericField = useNumericField()
const props = defineProps({ sale: Boolean, creating: Boolean, panel: Object, token: String })
const emit = defineEmits(['reload', 'navigate'])
const toast = useToast()
const invoice = ref()
const salesLabels = { paid: 'receivedAmount', refund: 'saleReturn', payment: 'salePayment',
  printPurchase: 'printSale', deletePurchase: 'deleteSale', deletePurchaseConfirm: 'deleteSaleConfirm',
  heldRefundNote: 'heldSaleRefund', purchasePaymentInvalid: 'salePaymentInvalid', newPurchase: 'newSale' }
const t = key => translate(props.sale ? salesLabels[key] || key : key)
const raw = ref()
const formVersion = ref(0)
const options = computed(() => {
  if (!raw.value) return null
  const labels = rows => rows.map(a => ({ ...a, label: [a.name, a.code, t('type' + a.type)].filter(Boolean).join(' · ') }))
  return { ...raw.value, suppliers: labels(props.sale ? raw.value.filters : raw.value.suppliers),
    customers: props.sale ? labels(raw.value.customers) : [], banks: labels(raw.value.banks),
    items: raw.value.items.map(item => ({ ...item, label: [item.name, item.sku].filter(Boolean).join(' · ') })) }
})
const rows = ref([])
const busy = ref(false)
const error = ref('')
const selected = ref()
const mode = ref('')
const settlement = reactive({ bank: undefined, amount: '', remarks: '' })
const search = ref('')
const sort = ref('')
const descending = ref(false)
const dates = ['startDate', 'endDate']
const filters = reactive({ supplier: 0, currency: 0, startDate: '', endDate: '' })
watch(calendar, (system, previous) => {
  for (const key of dates) {
    const iso = previous ? readDate(filters[key], previous)?.toString() : today(timeZone).toString()
    filters[key] = iso ? dateText(calendarDate(iso, system)) : ''
  }
}, { immediate: true })
const fields = ['number', 'account', 'currency', 'totalAmount', 'paid', 'remainingAmount', 'lineCount', 'remarks', 'purchaseStatus', 'date']
const columns = computed(() => [...fields, 'action'].map(accessorKey => displayColumn(accessorKey, t(accessorKey))))
const lineFields = ['item', 'purchaseUnit', 'quantity', 'unitPrice', 'totalAmount', 'warehouse', 'remarks']
const lineColumns = computed(() => lineFields.map((field, i) => ({
  accessorKey: ['itemName', 'unitName', 'quantity', 'unitPrice', 'totalAmount', 'warehouseName', 'remarks'][i], header: t(field), cell: ({ getValue }) => displayValue(field, getValue()),
})))
const format = iso => dateText(calendarDate(iso, calendar.value))
const status = row => t(row.refunded ? 'refunded' : row.held ? 'held' : Number(row.remainingAmount) ? 'outstanding' : 'settled')
const results = computed(() => {
  const day = new Intl.DateTimeFormat('sv-SE', { timeZone })
  const time = new Intl.DateTimeFormat('en-GB', { timeZone, timeStyle: 'medium', hourCycle: 'h23' })
  const terms = search.value.trim().toLowerCase().split(/\s+/)
  const data = rows.value.map(row => {
    const iso = day.format(new Date(row.date))
    const display = { ...row, iso, timestamp: row.date, date: format(iso) + ' ' + time.format(new Date(row.date)), currencyId: row.currency,
      currency: row.currencyName, purchaseStatus: status(row) }
    return display
  }).filter(row => {
    const value = fields.map(k => row[k]).join(' ').toLowerCase()
    return terms.every(term => value.includes(term))
  })
  const collator = new Intl.Collator(locales[language.value], { numeric: true, sensitivity: 'base' })
  const k = sort.value === 'date' ? 'timestamp' : sort.value
  if (k) data.sort((a, b) => (descending.value ? -1 : 1) *
    (['totalAmount', 'paid', 'remainingAmount'].includes(k) ? Number(a[k]) - Number(b[k]) : collator.compare(a[k], b[k])))
  return data
})
function order(key) {
  descending.value = sort.value === key && !descending.value
  sort.value = key
}
async function api(path, body, method = body ? 'POST' : 'GET') {
  const response = await fetch((props.sale ? '/api/sales' : '/api/purchases') + path, {
    method, headers: { 'X-CSRF-TOKEN': props.token, 'Content-Type': 'application/json' }, body: JSON.stringify(body),
  })
  if ([401, 403].includes(response.status)) emit('reload')
  if (response.status === 204) return
  const result = await response.json().catch(() => null)
  if (!response.ok) throw new Error(result?.error || (response.status === 400 ? 'invalid' : 'error'))
  return result
}
async function execute(task) {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try { await task() }
  catch (e) {
    error.value = t(e.message) !== e.message ? e.message : 'error'
    if (mode.value === 'inventoryEdit' || props.creating) toast.add({ title: t(error.value), color: 'error' })
  } finally { busy.value = false }
}
async function list() {
  const query = new URLSearchParams({ [props.sale ? 'customer' : 'supplier']: filters.supplier, currency: filters.currency })
  for (const field of dates) {
    if (!filters[field]) continue
    const date = readDate(filters[field], calendar.value)
    if (!date) throw new Error('historyDates')
    query.set(field === 'startDate' ? 'start' : 'end', date.toString())
  }
  rows.value = await api('?' + query)
}
function load() {
  return execute(async () => {
    raw.value = await api('/options')
    if (!props.creating) await list()
  })
}
watch(() => props.panel, load, { immediate: true })
function close() {
  mode.value = ''
  selected.value = null
  error.value = ''
  invoice.value = null
  if (props.creating) emit('navigate', props.sale ? 'sales' : 'purchases')
}
async function resetNew() {
  raw.value = null
  formVersion.value++
  raw.value = await api('/options')
}
function actions(row) {
  const entries = [['details', 'eye'], ['printPurchase', 'printer']]
  if (!row.refunded) {
    if (row.held) entries.push(['inventoryEdit', 'pencil'])
    if ((props.sale || !row.held) && Number(row.remainingAmount) > 0) entries.push(['payment', 'wallet'])
    entries.push(['refund', 'undo-2'])
    if (row.held && !row.stock) entries.push(['deletePurchase', 'trash-2'])
  }
  return entries.map(([key, icon]) => ({ label: t(key), icon: 'i-lucide-' + icon,
    color: key === 'deletePurchase' ? 'error' : undefined, onSelect: () => open(row, key) }))
}
async function showInvoice(id, autoPrint) {
  const data = await api('/' + id + '/invoice')
  invoice.value = { data, autoPrint }
}
function open(row, key) {
  return execute(async () => {
    if (props.sale && ['details', 'printPurchase'].includes(key)) return showInvoice(row.id, key === 'printPurchase')
    const lines = ['details', 'inventoryEdit', 'printPurchase'].includes(key) ? await api('/' + row.id) : []
    selected.value = { ...row, currency: row.currencyId, lines }
    Object.assign(settlement, { bank: undefined, amount: '', remarks: '' })
    mode.value = key === 'printPurchase' ? 'details' : key
    if (key === 'printPurchase') {
      await nextTick()
      window.print()
    }
  })
}
const dialog = computed(() => ['payment', 'refund', 'deletePurchase'].includes(mode.value))
const available = computed(() => mode.value === 'payment' ? selected.value?.remainingAmount : selected.value?.paid)
const after = computed(() => remaining(available.value, settlement.amount))
function save(input, autoPrint = false) {
  return execute(async () => {
    let saved
    if (input) saved = await api('', input)
    else {
      const path = '/' + selected.value.id
      if (mode.value === 'deletePurchase') await api(path, undefined, 'DELETE')
      else {
        const amount = decimal(settlement.amount)
        if (!validAmount(amount) || Number(amount) < 0 || Number(after.value) < 0 ||
          (mode.value === 'payment' && !Number(amount)) || (Number(amount) && !settlement.bank)) throw new Error('purchasePaymentInvalid')
        await api(path + '/' + mode.value, { ...settlement, amount, bank: settlement.bank || 0 })
      }
    }
    toast.add({ title: t('saved'), color: 'success' })
    if (props.creating) await resetNew()
    else {
      close()
      await list()
    }
    if (saved && autoPrint) await showInvoice(saved.id, true)
  })
}
function print() { window.print() }
</script>

<template>
  <UAlert v-if="error && !dialog" color="error" variant="soft" :title="t(error)"
    :actions="!options ? [{ label: t('retry'), onClick: load }] : []" />
  <UProgress v-if="busy && !options" />
  <SaleInvoice v-if="invoice" v-bind="invoice" :has-logo="panel.hasLogo" @close="invoice = null" @new-sale="creating ? (invoice = null) : emit('navigate', 'newSale')" />
  <UContainer v-if="options && (creating || mode === 'inventoryEdit')" v-show="!invoice" class="w-full max-w-none px-0 sm:px-0 lg:px-0">
    <PurchaseEditor :key="formVersion" :sale="sale" :options="options" :busy="busy" :purchase="selected" :reset-currency="formVersion > 0"
      @print="id => execute(() => showInvoice(id, true))" @submit="save" @cancel="close" @reset="execute(resetNew)" />
  </UContainer>
  <UCard v-else-if="mode === 'details'" class="purchase-print bg-elevated min-w-0" :ui="{ body: 'space-y-4', footer: 'flex gap-2 print:hidden' }">
    <UPageCard variant="naked" :title="panel.company + ' · ' + t('number') + ' ' + digits(selected.number)"
      :description="[selected.account, digits(format(selected.iso)), selected.currencyName, status(selected)].join(' · ')" />
    <UTable :columns="lineColumns" :data="selected.lines" :ui="{ td: 'text-start whitespace-normal', th: 'text-start whitespace-normal' }" />
    <UPageGrid class="grid-cols-1 sm:grid-cols-3 gap-3">
      <UPageCard v-for="k in ['totalAmount', 'paid', 'remainingAmount']" :key="k" :title="t(k)" :description="money(selected[k]) + ' ' + selected.currencyName" />
    </UPageGrid>
    <UAlert v-if="selected.remarks" variant="soft" color="neutral" :title="t('remarks')" :description="selected.remarks" />
    <template #footer>
      <UButton icon="i-lucide-printer" :label="t('printPurchase')" @click="print" />
      <UButton color="neutral" variant="outline" :label="t('close')" @click="close" />
    </template>
  </UCard>
  <template v-else-if="options && !invoice">
    <UCard class="bg-elevated">
      <UForm :state="filters" :disabled="busy" @submit="execute(list)">
        <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 items-end gap-4">
          <UFormField name="supplier" :label="t('supplier')">
            <USelectMenu v-model="filters.supplier" :items="[{ id: 0, label: t('all') }, ...options.suppliers]" value-key="id" class="w-full" />
          </UFormField>
          <UFormField name="currency" :label="t('currency')">
            <USelectMenu v-model="filters.currency" :items="[{ id: 0, name: t('all') }, ...options.currencies]" label-key="name" value-key="id" class="w-full" />
          </UFormField>
          <UFormField v-for="key in dates" :key="key" :name="key" :label="t(key)">
            <StockDate v-model="filters[key]" :label="t(key)" />
          </UFormField>
          <UButton block type="submit" :loading="busy" color="neutral" variant="outline" :label="t('search')" icon="i-lucide-search" />
          <UButton block icon="i-lucide-plus" :label="t('newPurchase')" @click="emit('navigate', sale ? 'newSale' : 'newPurchase')" />
        </UPageGrid>
      </UForm>
    </UCard>
    <UCard class="bg-elevated min-w-0 overflow-hidden" :ui="{ header: 'flex flex-wrap gap-3 justify-between items-center', body: 'p-0 sm:p-0' }">
      <template #header>
        <UBadge variant="subtle" :label="t('records') + ' · ' + digits(results.length)" />
        <UInput v-model="search" dir="auto" :placeholder="t('historySearch')" :aria-label="t('historySearch')" icon="i-lucide-search" />
        <UFieldGroup class="w-full lg:hidden">
          <USelect :model-value="sort || undefined" :items="fields.map(value => ({ value, label: t(value) }))" class="grow"
            :placeholder="t('sortBy')" @update:model-value="order" />
          <UButton color="neutral" variant="outline" :disabled="!sort" :label="t(descending ? 'descending' : 'ascending')" @click="order(sort)" />
        </UFieldGroup>
      </template>
      <UPageList v-if="results.length" divide class="lg:hidden">
        <UPageCard v-for="row in results" :key="row.id" variant="naked" class="p-4 break-words"
          :title="'#' + digits(row.number) + ' · ' + row.account" :description="[digits(row.date), row.currency, row.remarks].filter(Boolean).join(' · ')"
          :ui="{ footer: 'flex flex-wrap gap-2 items-center' }">
          <template #footer>
            <UBadge :label="row.purchaseStatus" variant="soft" />
            <UBadge v-for="key in ['totalAmount', 'paid', 'remainingAmount', 'lineCount']" :key="key" color="neutral" variant="soft" :label="t(key) + ' · ' + displayValue(key, row[key])" />
            <UDropdownMenu :items="actions(row)">
              <UButton icon="i-lucide-ellipsis" :label="t('action')" variant="outline" :disabled="busy" />
            </UDropdownMenu>
          </template>
        </UPageCard>
      </UPageList>
      <UTable :data="results" :columns="columns" :loading="busy" :empty="t('empty')" :class="results.length ? 'hidden lg:block' : ''"
        :ui="{ td: 'text-start max-w-52 whitespace-normal break-words', th: 'text-start bg-muted' }">
        <template v-for="key in fields" :key="key" #[`${key}-header`]>
          <UButton variant="ghost" :color="sort === key ? 'primary' : 'neutral'" :label="t(key)" class="-ms-2"
            :trailing-icon="sort !== key ? 'i-lucide-arrow-up-down' : descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'" @click="order(key)" />
        </template>
        <template #purchaseStatus-cell="{ row }">
          <UBadge :color="row.original.refunded ? 'neutral' : row.original.held ? 'warning' : 'primary'" variant="soft" :label="row.original.purchaseStatus" />
        </template>
        <template #action-cell="{ row }">
          <UDropdownMenu :items="actions(row.original)">
            <UButton icon="i-lucide-ellipsis" :aria-label="t('action')" color="neutral" variant="outline" :disabled="busy" />
          </UDropdownMenu>
        </template>
      </UTable>
    </UCard>
  </template>
  <UModal :open="dialog" :title="t(mode)" :dismissible="!busy"
    :description="selected ? '#' + selected.number + ' · ' + selected.account + ' · ' + selected.currencyName : ''"
    @update:open="value => !value && close()">
    <template #body>
      <UForm v-if="dialog" :state="settlement" :disabled="busy" class="space-y-4" @submit="save()">
        <UAlert v-if="mode === 'deletePurchase'" color="warning" variant="soft" :title="t('deletePurchaseConfirm')" />
        <template v-else>
          <UAlert v-if="mode === 'refund' && selected.held" color="warning" variant="soft" :title="t('heldRefundNote')" />
          <UPageCard variant="subtle" :title="selected.account">
            <UBadge v-for="key in ['totalAmount', 'paid', 'remainingAmount']" :key="key" class="whitespace-normal"
              variant="soft" color="neutral" :label="t(key) + ' · ' + money(selected[key]) + ' (' + amountWords(selected[key], language) + ')'" />
            <PurchaseBalance :sale="sale" :account="sale ? selected.customer : selected.supplier" :currency="selected.currency" />
          </UPageCard>
          <UFormField name="bank" :label="t('bank')" :required="mode === 'payment' || Number(decimal(settlement.amount)) > 0">
            <USelectMenu v-model="settlement.bank" :items="options.banks" value-key="id" :placeholder="t('bank')" class="w-full" clear />
            <template #help><PurchaseBalance :sale="sale" :account="settlement.bank" :currency="selected.currency" /></template>
          </UFormField>
          <UFormField name="amount" :label="t('currencyAmount')" :required="mode === 'payment'" :help="amountWords(decimal(settlement.amount), language)">
            <UInput v-bind="numericField(settlement, 'amount')" class="w-full" />
          </UFormField>
          <UAlert v-if="mode === 'payment'" variant="soft" :title="t('remainingAmount') + ' · ' + money(after)" :description="amountWords(after, language)" />
          <UFormField name="remarks" :label="t('remarks')">
            <UTextarea v-model="settlement.remarks" dir="auto" class="w-full" />
          </UFormField>
        </template>
        <UAlert v-if="error" color="error" variant="soft" :title="t(error)" />
        <UFieldGroup>
          <UButton type="submit" :loading="busy" :color="mode === 'deletePurchase' ? 'error' : 'primary'" :label="t(mode)" />
          <UButton color="neutral" variant="outline" :label="t('cancel')" @click="close" />
        </UFieldGroup>
      </UForm>
    </template>
  </UModal>
</template>

<style>
@media print {
  body:has(.purchase-print) *:not(:has(.purchase-print), .purchase-print, .purchase-print *) { display: none !important; }
  body:has(.purchase-print) *:has(.purchase-print) {
    display: block !important;
    position: static !important;
    overflow: visible !important;
    height: auto !important;
    padding: 0 !important;
  }
  body:has(.purchase-print) .purchase-print { box-shadow: none; }
  .purchase-print table { width: 100%; font-size: 10pt; }
}
</style>
