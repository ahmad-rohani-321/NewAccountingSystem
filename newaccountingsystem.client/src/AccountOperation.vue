<script setup>

import { useNumericField, displayValue, money } from './numberFormat'
import { computed, onMounted, reactive, ref } from 'vue'
import { today } from '@internationalized/date'
import { useToast } from '#imports'
import { t } from './locale'
import { language, calendar } from './preferences'
import { calendarDate, dateText, months, readDate, timeZone } from './calendar'
import { accountListing, decimal, validAmount } from './accountAmounts.js'
import StockDate from './StockDate.vue'

const numericField = useNumericField()
const props = defineProps({ action: Object, token: String, date: Function })
const emit = defineEmits(['close', 'saved', 'reload'])
const { row, key } = props.action
const toast = useToast()
const salary = key === 'salary'
const shares = key === 'shares'
const toggle = key === 'activate' || key === 'deactivate'
const busy = ref(false)
const error = ref('')
const data = ref()
const form = reactive({ source: undefined, currency: undefined, month: undefined, amount: '', remarks: '',
  date: dateText(calendarDate(today(timeZone).toString(), calendar.value)) })
const sources = computed(() => data.value?.sources?.map(a => ({ ...a, label: a.name + ' · ' + a.code })) || [])
const selected = computed(() => sources.value.find(a => a.id === form.source))
const periods = computed(() => months[language.value].split(' ').map((label, i) => ({ label, value: i + 1 })))
const search = ref('')
const order = ref(shares ? 'id' : '')
const descending = ref(shares)
const fields = shares ? ['id', 'date', 'currencyAmount', 'currency', 'remarks'] : ['currency', 'balance']
const display = (field, value) => field === 'date' ? props.date(value) : displayValue(field, value)
const columns = computed(() => fields.map(k => ({
  accessorKey: k, header: t(k), cell: ({ getValue }) => display(k, getValue()),
})))
const records = computed(() => accountListing(shares ? data.value.history : data.value, fields,
  display, search.value, order.value, descending.value, language.value))
function sort(field) {
  descending.value = order.value === field && !descending.value
  order.value = field
}

async function request(path, body) {
  const response = await fetch('/api/accounts/' + row.id + '/' + path, body ? {
    method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': props.token },
    body: JSON.stringify(body),
  } : { cache: 'no-store' })
  if (response.status === 401) emit('reload')
  if (!response.ok) {
    const issue = await response.json().catch(() => ({}))
    error.value = issue.error || (response.status === 403 ? 'denied' : 'error')
    return
  }
  return response.status === 204 ? true : response.json()
}
async function load() {
  if (toggle) return
  busy.value = true
  error.value = ''
  try {
    data.value = await request(key === 'balance' ? 'balances' : 'funding')
    if (salary) form.currency = data.value?.currencyId
  } catch { error.value = 'error' }
  finally { busy.value = false }
}
async function save() {
  if (busy.value) return
  const payload = { active: key === 'activate' }
  if (!toggle) {
    const amount = decimal(form.amount)
    const date = readDate(form.date, calendar.value)?.toString()
    if (!form.source || !form.currency || !String(form.amount).trim() || !validAmount(form.amount) ||
      Number(amount) < 0 || (salary && !form.month) ||
      (shares && (!Number(amount) || !form.remarks.trim() || !date || date > today(timeZone).toString()))) {
      error.value = shares ? 'invalidShare' : 'invalid'
      return
    }
    Object.assign(payload, { source: form.source, currency: form.currency, remarks: form.remarks, amount },
      salary ? { month: form.month } : { date })
  }
  busy.value = true
  error.value = ''
  try {
    if (!await request(toggle ? 'activation' : key, payload)) return
    toast.add({ title: t('saved'), color: 'success' })
    emit('saved')
    if (shares) {
      form.amount = ''
      form.remarks = ''
      await load()
    } else emit('close')
  } catch { error.value = 'error' }
  finally { busy.value = false }
}
onMounted(load)
</script>

<template>
  <UModal :open="true" :title="t(key)" :description="row.name + ' · ' + row.code"
    :dismissible="!busy" :close="!busy" :ui="{ content: shares ? 'sm:max-w-3xl' : 'sm:max-w-lg' }"
    @update:open="open => !open && emit('close')">
    <template #body>
      <UProgress v-if="busy" class="mb-3" />
      <UAlert v-if="error" color="error" variant="soft" class="mb-3" :title="t(error)"
        :actions="!data && !toggle ? [{ label: t('retry'), onClick: load }] : []" />
      <UAlert v-if="toggle" :title="t(key + 'Account')" :color="row.isActive ? 'warning' : 'primary'" variant="soft" />
      <template v-else-if="data && (shares || salary)">
        <UForm v-if="salary || row.isActive" id="account-operation" :state="form" :disabled="busy" class="space-y-4" @submit="save">
          <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-2 gap-4">
            <UFormField :label="t(salary ? 'type1' : 'bank')" required
              :help="salary && selected ? t('balance') + ' · ' + money(selected.balance) + ' ' + data.currency : undefined">
              <USelectMenu v-model="form.source" :items="sources" value-key="id" class="w-full" :placeholder="t('search')" />
            </UFormField>
            <UFormField v-if="salary" :label="t('salaryMonth')" required>
              <USelect v-model="form.month" :items="periods" class="w-full" />
            </UFormField>
            <UFormField v-else :label="t('currency')" required>
              <USelect v-model="form.currency" :items="data.currencies" label-key="name" value-key="id" class="w-full" />
            </UFormField>
            <UFormField :label="t('currencyAmount')" required>
              <UInput v-bind="numericField(form, 'amount')" class="w-full" />
            </UFormField>
            <UFormField v-if="shares" :label="t('date')" required>
              <StockDate v-model="form.date" :label="t('date')" />
            </UFormField>
          </UPageGrid>
          <UFormField :label="t('remarks')" :required="shares">
            <UTextarea v-model="form.remarks" dir="auto" class="w-full" />
          </UFormField>
        </UForm>
      </template>
      <template v-if="data && (shares || key === 'balance')">
        <UInput v-model="search" dir="auto" class="my-3" icon="i-lucide-search" :placeholder="t('search')" />
        <UTable :columns="columns" :data="records" :empty="t('empty')">
          <template v-for="field in fields" :key="field" #[`${field}-header`]>
            <UButton variant="ghost" :label="t(field)" @click="sort(field)"
              :trailing-icon="order !== field ? 'i-lucide-arrow-up-down' : descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'" />
          </template>
        </UTable>
      </template>
    </template>
    <template #footer>
      <UButton color="neutral" variant="outline" :disabled="busy" :label="t(key === 'balance' ? 'close' : 'cancel')" @click="emit('close')" />
      <UButton v-if="toggle" :loading="busy" :color="row.isActive ? 'error' : 'primary'" :label="t(key)" @click="save" />
      <UButton v-else-if="data && (salary || (shares && row.isActive))" type="submit" form="account-operation"
        :loading="busy" :label="t(salary ? 'salary' : 'save')" />
    </template>
  </UModal>
</template>
