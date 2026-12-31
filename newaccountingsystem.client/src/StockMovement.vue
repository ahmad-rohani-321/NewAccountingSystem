<script setup>

import { useNumericField, quantity, digits } from './numberFormat'
import { computed, onMounted, ref, watch } from 'vue'
import { today } from '@internationalized/date'
import { calendar } from './preferences'
import { calendarDate, dateText, readDate, timeZone } from './calendar'
import { decimal, validAmount } from './accountAmounts'
import { t } from './locale'
import StockDate from './StockDate.vue'

const numericField = useNumericField()
const props = defineProps({ mode: String, source: Object, token: String })
const emit = defineEmits(['cancel', 'reload', 'saved'])
const entry = props.mode === 'newStock'
const transfer = props.mode === 'transferStock'
const options = ref()
const busy = ref(false)
const error = ref('')
let sequence = 0
function blank() {
  return {
    key: ++sequence, date: dateText(calendarDate(today(timeZone).toString(), calendar.value)),
    itemId: props.source?.itemId, quantity: '', price: '', remarks: '', error: '',
  }
}
const rows = ref([blank()])
const warehouses = computed(() => options.value.warehouses.filter(w => w.id !== props.source?.warehouseId))
const types = computed(() => options.value.types.map(x => ({ id: x.id, name: t('movement' + x.id) })))
const units = row => options.value.units.filter(u => u.itemId === row.itemId)
watch(calendar, (system, previous) => {
  for (const row of rows.value) {
    const iso = readDate(row.date, previous)?.toString()
    row.date = iso ? dateText(calendarDate(iso, system)) : ''
  }
})
async function load() {
  error.value = ''
  try {
    const response = await fetch('/api/stock-items/options', { cache: 'no-store' })
    if ([401, 403].includes(response.status)) return emit('reload')
    if (!response.ok) throw new Error()
    options.value = await response.json()
  } catch { error.value = 'error' }
}
onMounted(load)

function validate() {
  for (const row of rows.value) {
    row.error = ''
    if (!readDate(row.date, calendar.value) || !row.itemId || !row.conversionId ||
      !validAmount(row.quantity) || Number(decimal(row.quantity)) <= 0 ||
      ((entry || transfer) && !row.warehouseId) || (entry && !validAmount(row.price)) ||
      (!entry && !row.remarks.trim()) || (!entry && !transfer && !row.typeId)) {
      row.error = entry ? 'stockEntryRequired' : 'stockMoveRequired'
    }
  }
  return rows.value.every(row => !row.error)
}
function add() {
  if (validate()) rows.value.push(blank())
}
function reset() {
  error.value = ''
  rows.value = [blank()]
}
async function save() {
  if (busy.value || !validate()) return
  error.value = ''
  busy.value = true
  try {
    const data = rows.value.map(row => ({
      date: readDate(row.date, calendar.value).toString(), itemId: row.itemId,
      conversionId: row.conversionId, warehouseId: row.warehouseId, typeId: row.typeId,
      quantity: decimal(row.quantity), price: decimal(row.price), remarks: row.remarks,
    }))
    const path = entry ? 'entries' : props.source.id + (transfer ? '/transfer' : '/withdraw')
    const response = await fetch('/api/stock-items/' + path, {
      method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': props.token },
      body: JSON.stringify(entry ? data : data[0]),
    })
    if ([401, 403].includes(response.status)) return emit('reload')
    if (response.ok) return emit('saved')
    const issue = await response.json().catch(() => null)
    if (issue?.row && rows.value[issue.row - 1]) rows.value[issue.row - 1].error = issue.error
    else error.value = issue?.error || 'invalid'
  } catch { error.value = 'error' }
  finally { busy.value = false }
}
</script>

<template>
  <UPageCard variant="naked" :title="t(mode)" :icon="entry ? 'i-lucide-package-plus' : transfer ? 'i-lucide-arrow-left-right' : 'i-lucide-package-minus'"
    :description="source ? [source.item, quantity(source.quantity) + ' ' + source.unit, source.warehouse].join(' · ') : undefined" />
  <UAlert v-if="source && source.quantity !== source.available" color="neutral" variant="soft"
    :title="t('sourceBalance') + ' · ' + quantity(source.available) + ' ' + source.unit" />
  <UAlert v-if="error" color="error" :title="t(error)" :actions="!options ? [{ label: t('retry'), onClick: load }] : []" />
  <UProgress v-if="!options && !error" />
  <UForm v-if="options" :state="rows" :disabled="busy" class="space-y-4" @submit="save">
    <UAlert v-if="transfer && !warehouses.length" color="warning" :title="t('stockDestination')" />
    <UCard v-for="(row, index) in rows" :key="row.key" class="bg-elevated"
      :ui="{ header: 'flex items-center justify-between gap-2', body: 'space-y-4' }">
      <template v-if="entry" #header>
        <UBadge variant="subtle" :label="t('bulkRow') + ' ' + digits(index + 1)" />
        <UButton type="button" icon="i-lucide-trash-2" color="error" variant="ghost" size="sm" :label="t('removeRow')"
          :disabled="busy || rows.length === 1" @click="rows.splice(index, 1)" />
      </template>
      <UAlert v-if="row.error" color="error" variant="soft" :title="t(row.error)" />
      <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
        <UFormField :label="t('date')" required class="min-w-0">
          <StockDate v-model="row.date" :label="t('date')" />
        </UFormField>
        <UFormField v-if="entry" :label="t('item')" required class="min-w-0">
          <USelectMenu v-model="row.itemId" :items="options.items" value-key="id" label-key="name" :placeholder="t('item')"
            class="w-full" @update:model-value="row.conversionId = undefined" />
        </UFormField>
        <UFormField :label="t('stockUnit')" required class="min-w-0"
          :error="row.itemId && !units(row).length ? t('noStockUnit') : undefined">
          <USelectMenu v-model="row.conversionId" :items="units(row)" value-key="id" label-key="name"
            :placeholder="t('stockUnit')" :disabled="busy || !row.itemId" class="w-full" />
        </UFormField>
        <UFormField v-if="entry || transfer" :label="t(transfer ? 'toWarehouse' : 'warehouse')" required class="min-w-0">
          <USelectMenu v-model="row.warehouseId" :items="warehouses" value-key="id" label-key="name"
            :placeholder="t(transfer ? 'toWarehouse' : 'warehouse')" class="w-full" />
        </UFormField>
        <UFormField v-else :label="t('transactionType')" required>
          <USelect v-model="row.typeId" :items="types" value-key="id" label-key="name" :placeholder="t('transactionType')" class="w-full" />
        </UFormField>
        <UFormField :label="t('quantity')" required>
          <UInput v-bind="numericField(row, 'quantity', 'inventory')" name="quantity" class="w-full" />
        </UFormField>
        <UFormField v-if="entry" :label="t('purchaseBasePrice')">
          <UInput v-bind="numericField(row, 'price')" name="price" class="w-full" />
        </UFormField>
        <UFormField :label="t('remarks')" :required="!entry" :class="entry ? 'sm:col-span-2 lg:col-span-3' : 'lg:col-span-2'">
          <UInput v-model="row.remarks" name="remarks" dir="auto" class="w-full" />
        </UFormField>
      </UPageGrid>
    </UCard>
    <UButton v-if="entry" type="button" block variant="soft" icon="i-lucide-plus" :label="t('addRow')" @click="add" />
    <UPageGrid class="grid-cols-1 sm:grid-cols-3 lg:grid-cols-3 gap-3">
      <UButton block type="submit" icon="i-lucide-check" :label="entry ? t('save') : t(mode)" :loading="busy" />
      <UButton v-if="entry" block type="button" color="neutral" variant="outline" icon="i-lucide-rotate-ccw" :label="t('resetItems')" @click="reset" />
      <UButton block type="button" color="neutral" variant="ghost" :label="t('cancel')" :disabled="busy" @click="emit('cancel')" />
    </UPageGrid>
  </UForm>
  <UButton v-else color="neutral" variant="ghost" :label="t('cancel')" @click="emit('cancel')" />
</template>
