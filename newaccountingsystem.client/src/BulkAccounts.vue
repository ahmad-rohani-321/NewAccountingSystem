<script setup>

import { useNumericField, digits } from './numberFormat'
import { computed, nextTick, onMounted, ref } from 'vue'
import { t } from './locale'
import { language } from './preferences'
import { decimal, validAmount } from './accountAmounts.js'

const numericField = useNumericField()
const props = defineProps({ token: { type: String, required: true }, contactsOnly: Boolean })
const emit = defineEmits(['cancel', 'saved', 'reload'])
const options = ref()
const rows = ref([])
const busy = ref(false)
const error = ref('')
let nextCode = 1
let nextKey = 1
const sheetError = ref('')
const types = computed(() => options.value.types.map(r => ({ label: t('type' + r.id), value: r.id })))
const rule = row => options.value.types.find(r => r.id === row.typeId)

function generateCode(reserved = []) {
  let code
  do { code = 'ACC' + String(nextCode++).padStart(3, '0') }
  while (reserved.includes(code) || rows.value.some(r => r.code.trim() === code))
  return code
}
function add() {
  const code = generateCode()
  rows.value.push({ key: nextKey++, initialCode: code, code, name: '', typeId: rows.value.at(-1)?.typeId,
    contact: {}, amounts: {}, details: false, balances: false, error: '' })
}
async function importSheet(file) {
  if (!file || busy.value) return
  sheetError.value = ''
  if (!file.name.toLowerCase().endsWith('.xlsx') || file.size > 5242880) {
    sheetError.value = t('invalidAccountWorkbook')
    return
  }
  busy.value = true
  try {
    const body = new FormData()
    body.set('file', file)
    const response = await fetch('/api/accounts/workbook', {
      method: 'POST', headers: { 'X-CSRF-TOKEN': props.token }, body,
    })
    if (response.status === 401) return emit('reload')
    const data = await response.json()
    if (!response.ok) {
      sheetError.value = data.row ? t('bulkRow') + ' ' + data.row + ' · ' + t('accountSheetRow')
        : t(response.status === 403 ? 'denied' : 'invalidAccountWorkbook')
      return
    }
    const kept = rows.value.filter(r => r.name || r.typeId || r.initialCode !== r.code)
    if (kept.length + data.rows.length > 100) {
      sheetError.value = t('bulkLimit')
      return
    }
    if (data.currencyIds.some(id => !options.value.currencies.some(c => c.id === id)) ||
      data.rows.some(cells => !types.value.some(type => type.value === Number(cells[0])))) {
      sheetError.value = t('invalidAccountWorkbook')
      return
    }
    if (!kept.length) nextCode = Number(options.value.nextCode.slice(3))
    const reserved = data.rows.map(cells => cells[2])
    rows.value = kept
    for (const [type, name, code, firstPhone, secondPhone, nic, email, address, ...balances] of data.rows) {
      const amounts = Object.fromEntries(data.currencyIds.map((id, i) => [id, balances[i]]).filter(([, value]) => value))
      const row = { key: nextKey++, name, code: code || generateCode(reserved), amounts,
        contact: { firstPhone, secondPhone, nic, email, address },
        details: !!(secondPhone || nic || email || address), balances: balances.some(Boolean) }
      changeType(row, Number(type))
      rows.value.push(row)
    }
    error.value = ''
    rows.value.forEach((row, index) => { row.error = validate(row, index) })
  } catch { sheetError.value = t('invalidAccountWorkbook') }
  finally { busy.value = false }
}
function changeType(row, id) {
  row.typeId = id
  row.error = ''
  if (!rule(row)?.contact) {
    row.contact = {}
    row.details = false
  }
  if (!rule(row)?.opening) {
    row.amounts = {}
    row.balances = false
  }
}
async function load() {
  error.value = ''
  try {
    const response = await fetch('/api/accounts/creation', { cache: 'no-store' })
    if (response.status === 401) return emit('reload')
    if (!response.ok) {
      error.value = response.status === 403 ? 'denied' : 'error'
      return
    }
    options.value = await response.json()
    if (props.contactsOnly) options.value.types = options.value.types.filter(type => type.contact && type.id !== 8)
    nextCode = Number(options.value.nextCode.slice(3))
    add()
    add()
  } catch { error.value = 'error' }
}
function validate(row, index) {
  if (!rule(row)) return 'accountTypeRequired'
  if (!row.name.trim()) return 'accountNameRequired'
  if (!row.code.trim()) return 'accountCodeRequired'
  const previous = rows.value.slice(0, index)
  if (previous.some(r => r.name.trim() === row.name.trim())) return 'duplicateAccountName'
  if (previous.some(r => r.code.trim() === row.code.trim())) return 'duplicateAccountCode'
  if (rule(row).contact && !row.contact.firstPhone?.trim()) return 'phoneRequired'
  if (Object.values(row.amounts).some(value => !validAmount(value))) return 'invalidBalance'
  return ''
}
function payload(row) {
  const { typeId, name, code } = row
  return {
    typeId, name, code,
    contact: rule(row).contact ? row.contact : undefined,
    balances: rule(row).opening ? Object.entries(row.amounts).map(([id, value]) =>
      ({ currencyId: Number(id), amount: decimal(value) })) : undefined,
  }
}
async function showErrors() {
  await nextTick()
  document.querySelector('[data-bulk-error]')?.scrollIntoView({ block: 'center' })
}
async function save() {
  if (busy.value) return
  error.value = ''
  rows.value.forEach((row, index) => { row.error = validate(row, index) })
  if (rows.value.some(row => row.error)) return showErrors()
  busy.value = true
  try {
    const response = await fetch('/api/accounts/bulk', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': props.token },
      body: JSON.stringify(rows.value.map(payload)),
    })
    if (response.status === 401) return emit('reload')
    const data = await response.json().catch(() => ({}))
    if (response.ok) return emit('saved', data)
    const row = rows.value[data.row - 1]
    if (row) row.error = data.detail.error
    else error.value = data.error || (response.status === 403 ? 'denied' : 'invalid')
    await showErrors()
  } catch { error.value = 'error' }
  finally { busy.value = false }
}
onMounted(load)
</script>

<template>
  <UAlert v-if="!options && error" color="error" :title="t(error)" :actions="[{ label: t('retry'), onClick: load }]" />
  <UProgress v-else-if="!options" />
  <UForm v-else :state="rows" :disabled="busy" class="space-y-4" @submit="save">
    <UAlert icon="i-lucide-layers" variant="soft" :title="t('bulkLimit')" />
    <UCard :ui="{ body: 'flex flex-wrap gap-3 items-center' }">
      <UButton type="button" icon="i-lucide-download" color="neutral" variant="outline" :label="t('itemTemplate')"
        :href="'/api/accounts/template?language=' + language + '&contactsOnly=' + contactsOnly" external download="Accounts.xlsx" />
      <UFileUpload accept=".xlsx" class="w-auto" :reset="true" :disabled="busy" @update:model-value="importSheet">
        <template #default="{ open }">
          <UButton type="button" icon="i-lucide-file-spreadsheet" :label="t('importSheet')" :disabled="busy" @click="open()" />
        </template>
      </UFileUpload>
    </UCard>
    <UAlert v-if="sheetError" color="error" variant="soft" :title="sheetError" />
    <UCard v-for="(row, index) in rows" :key="row.key" class="bg-elevated"
      :ui="{ body: 'space-y-4', header: 'flex items-center justify-between flex-wrap gap-2 py-3 sm:py-3' }">
      <template #header>
        <UBadge variant="subtle" :label="t('bulkRow') + ' ' + digits(index + 1)" />
        <UButton type="button" icon="i-lucide-trash-2" color="error" variant="ghost" size="sm"
          :disabled="busy || rows.length === 1" :label="t('removeRow')" @click="rows.splice(index, 1)" />
      </template>
      <UAlert v-if="row.error" data-bulk-error color="error" variant="soft" :title="t(row.error)" />
      <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <UFormField :label="t('accountType')" required>
          <USelect :model-value="row.typeId" :items="types" :placeholder="t('accountTypeRequired')"
            class="w-full" @update:model-value="changeType(row, $event)" />
        </UFormField>
        <UFormField v-for="key in ['name', 'code']" :key="key" :label="t(key === 'name' ? 'accountName' : key)" required>
          <UInput v-model="row[key]" :name="key + index" class="w-full" dir="auto" autocomplete="off" />
        </UFormField>
        <UFormField v-if="rule(row)?.contact" :label="t('firstPhone')" required>
          <UInput v-model="row.contact.firstPhone" :name="'phone' + index" class="w-full" dir="auto" inputmode="tel" />
        </UFormField>
      </UPageGrid>
      <UButton v-if="rule(row)?.contact" type="button" color="neutral" variant="ghost" icon="i-lucide-contact"
        :label="t('contactDetails')" :aria-expanded="row.details" @click="row.details = !row.details" />
      <UButton v-if="rule(row)?.opening" type="button" variant="ghost" icon="i-lucide-wallet"
        :label="t('openingBalances')" :aria-expanded="row.balances" @click="row.balances = !row.balances" />
      <UPageGrid v-if="row.details" class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
        <UFormField v-for="key in ['secondPhone','nic','email','address']" :key="key" :label="t(key)">
          <UInput v-model="row.contact[key]" class="w-full" dir="auto" />
        </UFormField>
      </UPageGrid>
      <template v-if="row.balances">
        <UAlert color="neutral" variant="soft" :title="t(options.currencies.length ? 'openingHint' : 'noCurrency')" />
        <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          <UFormField v-for="c in options.currencies" :key="c.id" :label="c.name" :hint="c.symbol">
            <UInput v-bind="numericField(row.amounts, c.id)" class="w-full" />
          </UFormField>
        </UPageGrid>
      </template>
    </UCard>
    <UAlert v-if="error" data-bulk-error color="error" :title="t(error)" />
    <UButton type="button" icon="i-lucide-plus" variant="soft" block :label="t('addRow')"
      :disabled="busy || rows.length >= 100" @click="add" />
    <UButton type="submit" icon="i-lucide-check" block :loading="busy" :label="t('saveAccounts') + ' (' + digits(rows.length) + ')'" />
    <UButton type="button" block color="neutral" variant="ghost" :label="t('cancel')" :disabled="busy" @click="emit('cancel')" />
  </UForm>
</template>
