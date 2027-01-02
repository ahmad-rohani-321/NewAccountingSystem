<script setup>

import { useNumericField, money, quantity, digits } from './numberFormat'
import { computed, reactive, ref, watch } from 'vue'
import { today } from '@internationalized/date'
import { calendar, language } from './preferences'
import { calendarDate, dateText, readDate, timeZone } from './calendar'
import { decimal, validAmount } from './accountAmounts'
import { amountWords } from './amountWords'
import { product, remaining, sum } from './purchaseAmounts'
import { t as translate } from './locale'
import { saleStock } from './saleStock.js'
import StockDate from './StockDate.vue'
import PurchaseBalance from './PurchaseBalance.vue'

const numericField = useNumericField()
const props = defineProps({ sale: Boolean, options: Object, purchase: Object, busy: Boolean, resetCurrency: Boolean })
const emit = defineEmits(['submit', 'cancel', 'reset', 'print'])
const party = props.sale ? 'customer' : 'supplier'
const labels = { paid: 'receivedAmount', purchaseLineInvalid: 'saleLineInvalid', holdPurchase: 'holdSale',
  purchasePaymentInvalid: 'salePaymentInvalid', stockApply: 'saleStockApply', stockSkip: 'saleStockSkip' }
const t = key => translate(props.sale ? labels[key] || key : key)
const error = ref('')
let key = 0
const localDate = iso => dateText(calendarDate(iso, calendar.value))
function initial() {
  const p = props.purchase
  return {
    id: p?.id || 0, number: p?.number ?? props.options.next,
    date: localDate(p?.iso || today(timeZone).toString()), [party]: p?.[party],
    currency: p?.currency || (props.resetCurrency ? undefined : props.options.currencies[0]?.id), bank: undefined,
    held: p?.held || false, stock: p?.stock ?? true, paid: p?.paid ?? '', remarks: p?.remarks || '',
    lines: (p?.lines || []).map(line => ({ ...line, key: ++key, salePrice: '' })),
  }
}
const form = reactive(initial())
watch(calendar, (_, previous) => {
  const iso = readDate(form.date, previous)?.toString()
  form.date = iso ? localDate(iso) : ''
})
const total = computed(() => sum(form.lines.map(line => line.totalAmount)))
const due = computed(() => remaining(total.value, form.paid))
const paymentHeld = computed(() => !props.sale && form.held && Number(decimal(form.paid)) > 0)
const currencyName = computed(() => props.options.currencies.find(c => c.id === form.currency)?.name)
const items = computed(() => new Map(props.options.items.map(item => [item.id, item])))
const units = line => items.value.get(line.item)?.units || []
const numeric = ['quantity', 'unitPrice', 'totalAmount']
const amounts = props.sale ? numeric : [...numeric, 'salePrice']
const { enough, checking, updatePrice } = saleStock(props.sale, form, units, recalculate, error)
function chooseItem(line, id) {
  line.item = id
  line.unit = units(line)[0]?.id
  if (props.sale) updatePrice(line)
}
function validLines() {
  return form.lines.every(line => line.item && line.unit && line.warehouse &&
    numeric.every(k => String(line[k] ?? '').trim() && validAmount(line[k])) &&
    (props.sale ? !line.pricing && Number(decimal(line.quantity)) > 0 && Number(decimal(line.unitPrice)) >= 0 &&
      Number(decimal(line.totalAmount)) === Number(product(line.quantity, line.unitPrice))
      : validAmount(line.salePrice) && Number(decimal(line.salePrice)) >= 0))
}
async function add() {
  if (!validLines()) {
    error.value = 'purchaseLineInvalid'
    return
  }
  error.value = ''
  if (!await enough()) return
  form.lines.push({ key: ++key, id: 0, item: undefined, unit: undefined, quantity: '', unitPrice: '',
    totalAmount: '', warehouse: props.options.warehouses[0]?.id, remarks: '', salePrice: '' })
}
function recalculate(line, field, value) {
  line[field] = value
  if (field === 'quantity' || field === 'unitPrice') line.totalAmount = product(line.quantity, line.unitPrice)
}
async function submit(autoPrint = false) {
  if (paymentHeld.value) return
  const date = readDate(form.date, calendar.value)?.toString()
  if (!form.lines.length || !validLines()) error.value = 'purchaseLineInvalid'
  else if (!date || !form[party] || !form.currency || !/^\d+$/.test(decimal(form.number)) || Number(decimal(form.number)) <= 0) error.value = 'invalid'
  else if (!validAmount(form.paid) || Number(decimal(form.paid)) < 0 || Number(due.value) < 0 ||
    (Number(decimal(form.paid)) > 0 && !form.bank) ||
    (props.sale && form.id && !form.held && Number(decimal(form.paid)) === 0 && form.bank)) error.value = 'purchasePaymentInvalid'
  else {
    error.value = ''
    if (!await enough()) return
    emit('submit', {
      ...form, date, number: Number(decimal(form.number)), bank: form.bank || 0, paid: decimal(form.paid),
      totalAmount: total.value, lines: form.lines.map(line => ({
        id: line.id, item: line.item, unit: line.unit, warehouse: line.warehouse, remarks: line.remarks,
        ...Object.fromEntries(amounts.map(k => [k, decimal(line[k])])),
      })),
    }, autoPrint)
  }
}
</script>

<template>
  <UForm :state="form" :disabled="busy || checking" class="space-y-4 min-w-0" @submit="submit()">
    <UCard class="bg-elevated">
      <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
        <UFormField name="number" :label="t('number')" required>
          <UInput v-bind="numericField(form, 'number', 'number')" class="w-full" />
        </UFormField>
        <UFormField name="date" :label="t('date')" required>
          <StockDate v-model="form.date" :label="t('date')" />
        </UFormField>
        <UFormField name="currency" :label="t('currency')" required>
          <USelectMenu v-model="form.currency" :items="options.currencies" label-key="name" value-key="id" class="w-full" />
        </UFormField>
        <UFormField v-for="field in [party, 'bank']" :key="field" :name="field" :label="t(field)"
          :required="field === party || Number(decimal(form.paid)) > 0">
          <USelectMenu v-model="form[field]" :items="options[field + 's']" value-key="id" :placeholder="t(field)"
            :search-input="{ placeholder: t('search'), dir: 'auto' }" :clear="field === 'bank'" class="w-full" />
          <template #help><PurchaseBalance :sale="sale" :account="form[field]" :currency="form.currency" /></template>
        </UFormField>
        <UFormField name="remarks" :label="t('remarks')">
          <UTextarea v-model="form.remarks" :rows="2" dir="auto" class="w-full" />
        </UFormField>
      </UPageGrid>
      <template #footer>
        <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-2 gap-4">
          <USwitch v-model="form.held" :label="t('holdPurchase')" :description="t(form.held ? 'holdNote' : 'postNote')" />
          <USwitch v-model="form.stock" :disabled="busy || !form.held" :label="t('affectStock')"
            :description="t((sale ? form.stock : form.id ? !form.held || form.stock : !form.held && form.stock) ? 'stockApply' : 'stockSkip')" />
        </UPageGrid>
      </template>
    </UCard>
    <UPageCard v-for="(line, index) in form.lines" :key="line.key" :title="t('item') + ' ' + digits(index + 1)"
      variant="outline" class="bg-elevated" :ui="{ container: 'p-4 sm:p-5 gap-3' }">
      <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
        <UFormField :label="t('item')" required :name="'item' + index" class="sm:col-span-2">
          <USelectMenu :model-value="line.item" :items="options.items" value-key="id" :placeholder="t('item')"
            class="w-full" :search-input="{ placeholder: t('search'), dir: 'auto' }"
            @update:model-value="id => chooseItem(line, id)" />
        </UFormField>
        <UFormField :label="t('purchaseUnit')" required :name="'unit' + index">
          <USelectMenu :model-value="line.unit" @update:model-value="id => { line.unit = id; if (sale) updatePrice(line) }" :items="units(line)" label-key="name" value-key="id" class="w-full" :placeholder="t('purchaseUnit')" />
        </UFormField>
        <UFormField :label="t('warehouse')" required :name="'warehouse' + index">
          <USelectMenu v-model="line.warehouse" :items="options.warehouses" label-key="name" value-key="id" class="w-full" />
        </UFormField>
        <UFormField v-for="field in amounts" :key="field" :name="field + index"
          :label="t(field)" :required="field !== 'salePrice'">
          <UInput :disabled="busy || checking || (field === 'unitPrice' && line.pricing)" v-bind="numericField(line, field, field === 'quantity' ? 'inventory' : 'accounting', recalculate)" class="w-full" />
        </UFormField>
        <UBadge v-if="sale && line.available != null" class="sm:col-span-2 lg:col-span-4" variant="soft"
          :color="line.short ? 'warning' : 'primary'" :label="t('saleAvailable') + ' · ' + quantity(line.available)" />
        <UFormField :label="t('remarks')" :name="'notes' + index" class="sm:col-span-2 lg:col-span-3">
          <UInput v-model="line.remarks" dir="auto" class="w-full" />
        </UFormField>
        <UButton color="error" variant="soft" icon="i-lucide-trash-2" class="self-end" block
          :label="t('removeRow')" @click="form.lines.splice(index, 1)" />
      </UPageGrid>
    </UPageCard>
    <UButton icon="i-lucide-plus" variant="outline" :label="t('addRow')" @click="add" />
    <UCard class="bg-elevated" :ui="{ footer: 'flex flex-wrap gap-2' }">
      <UPageGrid class="grid-cols-1 sm:grid-cols-3 gap-4">
        <UFormField v-for="field in ['totalAmount', 'paid', 'remainingAmount']" :key="field" :name="field" :label="t(field)"
          :help="amountWords(field === 'paid' ? decimal(form.paid) : field === 'totalAmount' ? total : due, language)">
          <UInput v-if="field === 'paid'" v-bind="numericField(form, 'paid')" class="w-full" />
          <UFieldGroup v-else class="w-full">
            <UInput :model-value="money(field === 'totalAmount' ? total : due)" readonly dir="ltr" class="min-w-0 flex-1" />
            <UBadge v-if="currencyName" color="neutral" variant="outline" class="max-w-[45%] whitespace-normal wrap-anywhere">
              {{ currencyName }}
            </UBadge>
          </UFieldGroup>
        </UFormField>
      </UPageGrid>
      <UAlert v-if="paymentHeld" class="mt-4" :title="t('purchasePaymentHeld')" color="warning" variant="soft" />
      <UAlert v-else-if="error" class="mt-4" :title="t(error)" color="error" variant="soft" />
      <template #footer>
        <UButton type="submit" :disabled="paymentHeld" :loading="busy" icon="i-lucide-save" :label="t('save')" />
        <UButton v-if="sale" icon="i-lucide-printer" variant="soft" :label="t('savePrint')" @click="submit(true)" />
        <UButton v-if="sale && form.id" icon="i-lucide-printer" variant="outline" :label="t('printSale')" @click="emit('print', form.id)" />
        <UButton v-if="!form.id" color="neutral" variant="outline" :label="t('clearEntry')" @click="emit('reset')" />
        <UButton color="neutral" variant="ghost" :label="t('cancel')" @click="emit('cancel')" />
      </template>
    </UCard>
  </UForm>
</template>
