<script setup>
import { computed, nextTick, onMounted, ref } from 'vue'
import { t } from './locale'
import { decimal, validAmount } from './accountAmounts.js'

const props = defineProps({ token: { type: String, required: true } })
const emit = defineEmits(['cancel', 'saved', 'reload'])
const options = ref()
const rows = ref([])
const busy = ref(false)
const error = ref('')
let nextCode = 1
const types = computed(() => options.value.types.map(r => ({ label: t('type' + r.id), value: r.id })))
const rule = row => options.value.types.find(r => r.id === row.typeId)

function add() {
  let code
  do { code = 'ACC' + String(nextCode++).padStart(3, '0') }
  while (rows.value.some(r => r.code.trim() === code))
  rows.value.push({ key: code, code, name: '', typeId: rows.value.at(-1)?.typeId,
    contact: {}, amounts: {}, details: false, balances: false, error: '' })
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
    <UCard v-for="(row, index) in rows" :key="row.key" class="bg-elevated"
      :ui="{ body: 'space-y-4', header: 'flex items-center justify-between flex-wrap gap-2 py-3 sm:py-3' }">
      <template #header>
        <UBadge variant="subtle" :label="t('bulkRow') + ' ' + (index + 1)" />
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
            <UInput v-model="row.amounts[c.id]" dir="ltr" inputmode="decimal" placeholder="0" class="w-full" />
          </UFormField>
        </UPageGrid>
      </template>
    </UCard>
    <UAlert v-if="error" data-bulk-error color="error" :title="t(error)" />
    <UButton type="button" icon="i-lucide-plus" variant="soft" block :label="t('addRow')"
      :disabled="busy || rows.length >= 100" @click="add" />
    <UButton type="submit" icon="i-lucide-check" block :loading="busy" :label="t('saveAccounts') + ' (' + rows.length + ')'" />
    <UButton type="button" block color="neutral" variant="ghost" :label="t('cancel')" :disabled="busy" @click="emit('cancel')" />
  </UForm>
</template>
