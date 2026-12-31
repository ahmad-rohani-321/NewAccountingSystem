<script setup>

import { useNumericField, money, digits } from './numberFormat'
import { computed, onMounted, ref, watch } from 'vue'
import { useToast } from '#imports'
import { localized, t as translate } from './locale'

const numericField = useNumericField()
const props = defineProps({ token: String, editable: Boolean, setupLocale: String })
const emit = defineEmits(['reload', 'busy'])
const t = key => props.setupLocale ? localized(key, props.setupLocale) : translate(key)
const direction = computed(() => props.setupLocale ? (props.setupLocale === 'en' ? 'ltr' : 'rtl') : undefined)
const toast = useToast()
const rows = ref([])
const busy = ref(false)
watch(busy, value => emit('busy', value))
const error = ref('')
const search = ref('')
const page = ref(1)
const status = ref('all')
const dialog = ref(false)
const draft = ref({})
const action = ref('')
const editing = computed(() => ['addCurrency', 'editCurrency'].includes(action.value))
const main = computed(() => rows.value.find(x => x.primary))
const active = computed(() => rows.value.filter(x => x.active))
const choices = computed(() => active.value.map(x => ({ label: x.name + ' · ' + x.symbol, value: x.id })))
const conversion = ref({})
const converted = ref('')
watch(conversion, () => { converted.value = '' }, { deep: true })
async function convert() {
  const { from, to, amount } = conversion.value
  const query = new URLSearchParams({ from, to, amount: decimal(amount) })
  busy.value = true
  error.value = ''
  converted.value = ''
  try {
    const data = await request('/convert?' + query)
    converted.value = money(data.result) + ' ' + active.value.find(x => x.id === to).symbol
  } catch (e) {
    error.value = e instanceof TypeError ? 'error' : e.message
  } finally { busy.value = false }
}
const tabs = computed(() => [
  { label: t('currencies'), icon: 'i-lucide-coins', slot: 'list' },
  { label: t('exchangeRates'), icon: 'i-lucide-arrow-left-right', slot: 'rates' },
])
const filters = computed(() => ['all', 'active', 'inactive'].map(value => ({ value, label: t(value) })))
const columns = computed(() => ['id', 'name', 'symbol', 'currency', 'isActive', ...(props.editable ? ['action'] : [])]
  .map(key => ({ accessorKey: key, header: key === 'id' ? '#' : t(key) })))
const filtered = computed(() => rows.value.filter(x =>
  (status.value === 'all' || x.active === (status.value === 'active')) &&
  [x.id, x.name, x.symbol].some(v => String(v).toLowerCase().includes(search.value.trim().toLowerCase()))))
watch([search, status], () => { page.value = 1 })

function open(key, item = {}) {
  action.value = key
  draft.value = { name: '', symbol: '', ...item }
  dialog.value = true
}
function actions(item) {
  const keys = ['editCurrency', item.active ? 'deactivate' : 'activate']
  if (item.active && !item.primary) keys.push('makeMain')
  return keys.map(key => ({ label: t(key), onSelect: () => open(key, item) }))
}
async function request(path = '', method = 'GET', body) {
  const response = await fetch('/api/currencies' + path, {
    method, headers: { 'X-CSRF-TOKEN': props.token, 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
  if (response.status === 401) emit('reload')
  if (!response.ok) {
    const data = await response.json().catch(() => null)
    throw new Error(data?.error || (response.status === 403 ? 'denied' : 'invalid'))
  }
  if (response.status !== 204) return response.json()
}
async function refresh(change) {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try {
    if (change) {
      await change()
      dialog.value = false
      toast.add({ title: t('saved'), color: 'success' })
    }
    rows.value = await request()
    const source = active.value.find(x => x.primary) || active.value[0]
    conversion.value = { from: source?.id, to: active.value.find(x => x !== source)?.id, amount: '1' }
    page.value = Math.min(page.value, Math.ceil(filtered.value.length / 10) || 1)
  } catch (e) {
    const message = e instanceof TypeError ? 'error' : e.message
    if (dialog.value) toast.add({ title: t(message), color: 'error' })
    else error.value = message
  } finally { busy.value = false }
}
function validate() {
  if (!editing.value) return []
  const errors = []
  if (draft.value.name.trim().length < 4) errors.push({ name: 'name', message: t('currencyNameRule') })
  if (draft.value.symbol.trim().length < 2) errors.push({ name: 'symbol', message: t('symbolRule') })
  return errors
}
function save() {
  const { id, name, symbol } = draft.value
  if (!editing.value) return refresh(() => request('/' + id + '/' + action.value, 'POST'))
  return refresh(() => request(id ? '/' + id : '', id ? 'PUT' : 'POST', { name, symbol }))
}
function decimal(value) {
  return String(value).trim().replace(/[۰-۹٠-٩]/g, d => String(d.charCodeAt(0) & 15)).replace('٫', '.').replace('−', '-')
}
function valid(value) {
  return /^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/.test(decimal(value)) && Number(decimal(value)) !== 0
}
function preview(row) {
  if (!valid(row.main) || !valid(row.sub)) return '—'
  const ratio = Number(decimal(row.sub)) / Number(decimal(row.main))
  return Number.isFinite(ratio) ? String(Number(ratio.toPrecision(12))) : '—'
}
function saveRates() {
  const prices = active.value.map(x => ({ id: x.id, main: decimal(x.main), sub: decimal(x.sub) }))
  if (prices.some(p => !valid(p.main) || !valid(p.sub))) {
    error.value = 'rateRule'
    return
  }
  return refresh(() => request('/rates', 'POST', { mainId: main.value.id, prices }))
}
onMounted(() => refresh())
</script>

<template>
  <UProgress v-if="busy" :aria-label="t('loading')" />
  <UAlert v-if="error" color="error" :title="t(error)"
    :actions="error === 'rateRule' ? [] : [{ label: t('retry'), onClick: () => refresh() }]" />
  <UPageCard v-if="setupLocale" variant="naked" :dir="direction" :lang="setupLocale"
    icon="i-lucide-coins" :title="t('currencies')" :description="t('setupCurrencies')">
    <UPageList v-if="rows.length" divide>
      <UPageCard v-for="row in rows" :key="row.id" variant="naked" class="py-2"
        :title="row.name" :description="row.symbol" :ui="{ footer: 'flex items-center gap-2 flex-wrap' }">
        <template #footer>
          <UBadge v-if="row.primary || !row.active" variant="subtle" :label="t(row.active ? 'mainCurrency' : 'inactive')" />
          <UButton v-else size="xs" variant="soft" :disabled="busy || !editable" :label="t('makeMain')" @click="open('makeMain', row)" />
          <UButton size="xs" color="neutral" variant="ghost" :disabled="busy || !editable" :label="t('editCurrency')" @click="open('editCurrency', row)" />
        </template>
      </UPageCard>
    </UPageList>
    <UButton block variant="soft" icon="i-lucide-plus" :disabled="busy || !editable" :label="t('addCurrency')" @click="open('addCurrency')" />
  </UPageCard>
  <UTabs v-else :items="tabs" variant="link" :ui="{ content: 'pt-4' }">
    <template #list>
      <UCard class="min-w-0 bg-elevated" :ui="{ header: 'flex flex-wrap gap-3', body: 'p-0 sm:p-0' }">
        <template #header>
          <UInput v-model="search" icon="i-lucide-search" :placeholder="t('search')" :aria-label="t('search')"
            dir="auto" class="grow basis-48" />
          <USelect v-model="status" :items="filters" :aria-label="t('isActive')" class="grow sm:grow-0" />
          <UButton v-if="editable" icon="i-lucide-plus" :label="t('addCurrency')" @click="open('addCurrency')" />
        </template>
        <UTable :columns="columns" :data="filtered.slice((page - 1) * 10, page * 10)" :empty="t('empty')">
          <template #currency-cell="{ row }">
            <UBadge variant="subtle" :color="row.original.primary ? 'primary' : 'neutral'"
              :label="t(row.original.primary ? 'mainCurrency' : 'secondary')" />
          </template>
          <template #isActive-cell="{ row }">
            <UBadge variant="soft" :color="row.original.active ? 'success' : 'neutral'"
              :label="t(row.original.active ? 'active' : 'inactive')" />
          </template>
          <template #action-cell="{ row }">
            <UDropdownMenu :items="actions(row.original)">
              <UButton icon="i-lucide-ellipsis" variant="ghost" color="neutral" :aria-label="t('action') + ' ' + row.original.name" />
            </UDropdownMenu>
          </template>
        </UTable>
        <template v-if="filtered.length > 10" #footer>
          <UPagination v-model:page="page" :total="filtered.length" :items-per-page="10" />
        </template>
      </UCard>
    </template>
    <template #rates>
      <UCard v-if="active.length > 1" class="mb-4 bg-elevated">
        <UForm :state="conversion" :disabled="busy" @submit="convert">
          <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 items-end gap-4">
            <UFormField :label="t('currencyAmount')">
              <UInput v-bind="numericField(conversion, 'amount')" class="w-full" />
            </UFormField>
            <UFormField v-for="key in ['from', 'to']" :key="key" :label="t(key === 'from' ? 'currencyFrom' : 'currencyTo')">
              <USelect v-model="conversion[key]" :items="choices" class="w-full" />
            </UFormField>
            <UButton type="submit" block :disabled="!valid(conversion.amount)" :label="t('convertAmount')" />
          </UPageGrid>
          <UAlert v-if="converted" class="mt-4" :title="converted" icon="i-lucide-equal" />
        </UForm>
      </UCard>
      <UForm :state="rows" :disabled="busy || !editable" class="space-y-4" @submit="saveRates">
        <UAlert v-if="!main" color="warning" :title="t('chooseMain')" />
        <UAlert v-else-if="!active.length" color="neutral" :title="t('empty')" />
        <UCard v-for="row in active" :key="row.id" class="bg-elevated">
          <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 items-center gap-4">
            <UPageCard variant="naked" :title="row.name" :description="row.primary ? t('mainCurrency') : row.symbol" />
            <UFormField v-for="key in ['main', 'sub']" :key="key" :label="t(key + 'Amount')"
              :hint="key === 'main' ? main?.symbol : row.symbol" :error="valid(row[key]) ? undefined : t('rateRule')">
              <UInput v-bind="numericField(row, key)" class="w-full" :name="key + row.id" />
            </UFormField>
            <UPageCard variant="naked" :title="t('unitRate')" :description="digits(preview(row)) + ' ' + row.symbol"
              :ui="{ title: 'text-sm font-medium text-muted', description: 'text-lg font-semibold text-primary tabular-nums' }" />
          </UPageGrid>
        </UCard>
        <UButton v-if="editable && main && active.length" type="submit" icon="i-lucide-check" :label="t('save')" :loading="busy" />
      </UForm>
    </template>
  </UTabs>
  <UModal v-model:open="dialog" :title="t(action)" :dismissible="!busy" :content="{ dir: direction, lang: setupLocale }">
    <template #body>
      <UForm :state="draft" :validate="validate" class="space-y-5" :disabled="busy" @submit="save">
        <template v-if="editing">
          <UFormField v-for="key in ['name', 'symbol']" :key="key" :name="key" :label="t(key)" required>
            <UInput v-model="draft[key]" dir="auto" class="w-full" />
          </UFormField>
        </template>
        <UPageCard v-else variant="naked" :title="draft.name" :description="draft.symbol" />
        <UButton type="submit" :color="action === 'deactivate' ? 'error' : 'primary'" block :loading="busy"
          :label="t(editing ? 'save' : action)" />
        <UButton type="button" block variant="ghost" color="neutral" :label="t('cancel')" @click="dialog = false" />
      </UForm>
    </template>
  </UModal>
</template>
