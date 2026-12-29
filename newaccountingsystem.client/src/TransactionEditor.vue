<script setup>
import { computed, reactive, ref, watch } from 'vue'
import { today } from '@internationalized/date'
import { useToast } from '#imports'
import StockDate from './StockDate.vue'
import { calendar, language } from './preferences'
import { calendarDate, dateText, readDate, timeZone } from './calendar'
import { t } from './locale'
import { decimal, validAmount } from './accountAmounts'
import { amountWords } from './amountWords'

const props = defineProps({ accounts: Array, currencies: Array, token: String })
const emit = defineEmits(['close', 'saved', 'reload'])
const toast = useToast()
const busy = ref(false)
const preview = ref()
const error = ref('')
const previewError = ref('')
function currencyName(side) {
  return props.currencies.find(c => c.id === form[side + 'Currency'])?.name || ''
}
function defaults() {
  const currency = props.currencies[0]?.id
  return { date: dateText(calendarDate(today(timeZone).toString(), calendar.value)),
    debitId: undefined, creditId: undefined, debitCurrency: currency, creditCurrency: currency,
    amount: '', remarks: '', image: null }
}
const form = reactive(defaults())
watch(calendar, (system, previous) => {
  const date = readDate(form.date, previous)
  form.date = date ? dateText(calendarDate(date.toString(), system)) : ''
})
const choices = computed(() => {
  const debit = props.accounts.filter(a => a.credits.length)
  const source = debit.find(a => a.id === form.debitId)
  return { debit, credit: source ? props.accounts.filter(a => source.id !== a.id && source.credits.includes(a.type)) : [] }
})
watch(() => form.debitId, () => { form.creditId = undefined }, { flush: 'sync' })
const amount = computed(() => validAmount(form.amount) && Number(decimal(form.amount)) > 0 ? decimal(form.amount) : '')
const params = computed(() => ({
  debitId: form.debitId || 0, creditId: form.creditId || 0,
  debitCurrency: form.debitCurrency || 0, creditCurrency: form.creditCurrency || 0, amount: amount.value || '0',
}))
watch(params, (query, _, cleanup) => {
  preview.value = null
  previewError.value = ''
  if (!query.debitId) return
  const controller = new AbortController()
  const timer = setTimeout(async () => {
    try {
      const response = await fetch('/api/transactions/preview?' + new URLSearchParams(query), { signal: controller.signal })
      const result = await response.json()
      if (controller.signal.aborted) return
      if (!response.ok) {
        previewError.value = result.error || 'invalid'
        return
      }
      // The reference preview uses JavaScript toFixed, while posting uses decimal rounding.
      const debit = Number(query.amount)
      const credit = debit / (Number(result.debitRate) / Number(result.creditRate))
      preview.value = {
        ...result,
        debitAfter: Number(result.debit) - Number(debit.toFixed(3)),
        creditAfter: Number(result.credit) + Number(credit.toFixed(3)),
      }
    } catch { if (!controller.signal.aborted) previewError.value = 'error' }
  }, 180)
  cleanup(() => { clearTimeout(timer); controller.abort() })
})

async function save() {
  if (busy.value) return
  const date = readDate(form.date, calendar.value)?.toString()
  if (!date || !form.debitId || !form.creditId || !form.debitCurrency || !form.creditCurrency || !amount.value || !form.remarks.trim()) {
    error.value = 'transactionRequired'
    return
  }
  if (form.image && (form.image.size > 5000000 || !/\.(png|jpe?g)$/i.test(form.image.name))) {
    error.value = 'transactionImage'
    return
  }
  const data = new FormData()
  for (const [key, value] of Object.entries({ ...params.value, date, remarks: form.remarks })) data.set(key, value)
  if (form.image) data.set('image', form.image)
  busy.value = true
  error.value = ''
  try {
    const response = await fetch('/api/transactions', {
      method: 'POST', headers: { 'X-CSRF-TOKEN': props.token }, body: data,
    })
    if ([401, 403].includes(response.status)) return emit('reload')
    if (!response.ok) {
      error.value = response.status === 413 ? 'transactionImage' : (await response.json()).error || 'invalid'
      return
    }
    toast.add({ title: t('saved'), color: 'success' })
    emit('saved')
  } catch { error.value = 'error' }
  finally { busy.value = false }
}
</script>

<template>
  <UCard class="bg-elevated">
    <template #header><UPageCard variant="naked" icon="i-lucide-arrow-right-left" :title="t('newTransaction')" /></template>
    <UForm :state="form" :disabled="busy" class="space-y-5" @submit="save">
      <UPageGrid class="grid-cols-1 md:grid-cols-2 lg:grid-cols-2 gap-4">
        <UFormField name="date" :label="t('date')" required>
          <StockDate v-model="form.date" :label="t('date')" />
        </UFormField>
        <UFormField name="amount" :label="t('currencyAmount')" required :help="amount && amountWords(amount, language)">
          <UInput v-model="form.amount" dir="ltr" inputmode="decimal" class="w-full" />
        </UFormField>
        <UCard v-for="side in ['debit', 'credit']" :key="side" variant="subtle" :ui="{ body: 'space-y-3' }">
          <UBadge :label="t(side)" :color="side === 'debit' ? 'neutral' : 'primary'" />
          <UFormField :name="side + 'Id'" :label="t('account')" required>
            <USelectMenu v-model="form[side + 'Id']" :items="choices[side]" value-key="id" class="w-full"
              :disabled="busy || !choices[side].length" :placeholder="t('account')" :search-input="{ dir: 'auto', placeholder: t('search') }" />
          </UFormField>
          <UFormField :name="side + 'Currency'" :label="t('currency')" required>
            <USelectMenu v-model="form[side + 'Currency']" :items="currencies" value-key="id" label-key="name" class="w-full"
              :search-input="{ dir: 'auto', placeholder: t('search') }" />
          </UFormField>
          <template v-if="preview && form[side + 'Id']">
            <UAlert v-for="key in form.creditId ? [side, side + 'After'] : [side]" :key="key" variant="soft" :color="key === side ? 'neutral' : 'primary'"
              :title="t(key === side ? 'currentBalance' : 'afterBalance') + ' · ' + preview[key] + ' ' + currencyName(side)"
              :description="amountWords(preview[key], language) + ' ' + currencyName(side)" />
            <UBadge v-if="side === 'credit' && amount" variant="outline" :label="t('credit') + ' · ' + preview.converted" />
          </template>
        </UCard>
        <UFormField name="remarks" :label="t('remarks')" required>
          <UTextarea v-model="form.remarks" dir="auto" :rows="4" class="w-full" />
        </UFormField>
        <UFormField name="image" :label="t('document')">
          <UFileUpload v-model="form.image" accept=".png,.jpg,.jpeg" :label="t('photo')" description="PNG, JPG, JPEG · 5 MB" />
        </UFormField>
      </UPageGrid>
      <UAlert v-if="error || previewError" variant="soft" color="error" :title="t(error || previewError)" />
      <UFieldGroup>
        <UButton type="submit" icon="i-lucide-check" :label="t('save')" :loading="busy" />
        <UButton variant="outline" color="neutral" :label="t('clearEntry')" @click="Object.assign(form, defaults()); error = ''" />
        <UButton variant="outline" color="neutral" :label="t('cancel')" @click="emit('close')" />
      </UFieldGroup>
    </UForm>
  </UCard>
</template>
