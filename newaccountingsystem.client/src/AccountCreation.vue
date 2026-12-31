<script setup>
import { useNumericField } from './numberFormat'

import { computed, onMounted, reactive, ref, watch } from 'vue'
import { t } from './locale'
import { decimal, validAmount } from './accountAmounts.js'

const numericField = useNumericField()
const props = defineProps({ token: { type: String, required: true }, accountId: Number, section: String })
const emit = defineEmits(['cancel', 'saved', 'reload'])
const options = ref()
const busy = ref(false)
const failure = ref('')
const form = reactive({ typeId: undefined, name: '', code: '' })
const contact = reactive({ firstPhone: '', secondPhone: '', nic: '', email: '', address: '' })
const amounts = reactive({})
const icons = {
  1: 'i-lucide-vault', 2: 'i-lucide-landmark', 3: 'i-lucide-user-round', 4: 'i-lucide-truck',
  5: 'i-lucide-handshake', 6: 'i-lucide-trending-up', 7: 'i-lucide-trending-down',
  8: 'i-lucide-chart-pie', 9: 'i-lucide-briefcase-business',
}
const types = computed(() => [true, false].map(isPerson => [
  { type: 'label', label: t(isPerson ? 'personAccounts' : 'ledgerAccounts') },
  ...options.value.types.filter(type => type.contact === isPerson)
    .map(type => ({ value: type.id, label: t('type' + type.id), icon: icons[type.id] })),
]).filter(group => group.length > 1))
const rule = computed(() => options.value?.types.find(type => type.id === form.typeId))

watch(rule, (next, previous) => {
  failure.value = ''
  if (previous?.contact && !next?.contact) {
    for (const key of Object.keys(contact)) contact[key] = ''
  }
  if (!next?.opening) {
    for (const id of Object.keys(amounts)) amounts[id] = '0'
  }
})

function validate() {
  const errors = []
  function add(name, key) { errors.push({ name, message: t(key) }) }
  if (!rule.value) add('typeId', 'accountTypeRequired')
  if (!form.name.trim()) add('name', 'accountNameRequired')
  if (!form.code.trim()) add('code', 'accountCodeRequired')
  if (rule.value?.contact && !contact.firstPhone.trim()) add('firstPhone', 'phoneRequired')
  if (rule.value?.opening) {
    for (const { id } of options.value.currencies) {
      if (!validAmount(amounts[id])) add('amount' + id, 'invalidBalance')
    }
  }
  return errors
}

async function request(path, payload) {
  const response = await fetch('/api/accounts' + path, payload ? {
    method: props.accountId ? 'PUT' : 'POST',
    headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': props.token },
    body: JSON.stringify(payload),
  } : { cache: 'no-store' })
  if (response.status === 401) emit('reload')
  if (!response.ok) {
    const result = await response.json().catch(() => null)
    throw new Error(result?.error || (response.status === 403 ? 'denied' : response.status === 400 ? 'invalid' : 'error'))
  }
  return response.json()
}

async function load() {
  failure.value = ''
  try {
    if (props.accountId) {
      options.value = await request('/' + props.accountId)
      Object.assign(form, options.value.account)
      Object.assign(contact, options.value.contact)
      return
    }
    options.value = await request('/creation')
    options.value.types = options.value.types.filter(type => props.section === 'contributors'
      ? type.id === 8 : props.section === 'accountManagement' ? type.contact && type.id !== 8 : !type.contact)
    if (options.value.types.length === 1) form.typeId = options.value.types[0].id
    form.code = options.value.nextCode
    for (const { id } of options.value.currencies) amounts[id] = '0'
  } catch (e) { failure.value = e instanceof TypeError ? 'error' : e.message }
}
async function save() {
  if (busy.value || !rule.value) return
  busy.value = true
  failure.value = ''
  try {
    const payload = { ...form }
    if (rule.value.contact) payload.contact = contact
    // Send decimal strings so JavaScript floating point cannot alter a ledger amount.
    if (rule.value.opening) payload.balances = options.value.currencies.map(({ id }) => ({
      currencyId: id, amount: decimal(amounts[id]),
    }))
    const account = await request(props.accountId ? '/' + props.accountId : '', payload)
    emit('saved', account)
  } catch (e) { failure.value = e instanceof TypeError ? 'error' : e.message }
  finally { busy.value = false }
}
onMounted(load)
</script>

<template>
  <UAlert v-if="!options && failure" color="error" :title="t(failure)" :actions="[{ label: t('retry'), onClick: load }]" />
  <UProgress v-else-if="!options" :aria-label="t('loading')" />
  <UForm v-else id="account-creation" :state="form" :validate="validate"
    class="space-y-5" :disabled="busy" @submit="save">
    <UPageGrid class="grid-cols-1 sm:grid-cols-1 lg:grid-cols-1 xl:grid-cols-3 items-start gap-5">
      <UPageList class="gap-5 xl:col-span-2">
        <UCard class="bg-elevated" :ui="{ body: 'space-y-5' }">
          <UPageCard variant="naked" orientation="horizontal" icon="i-lucide-contact-round"
            :title="t('accountDetails')" :ui="{ container: 'lg:grid-cols-1', leading: 'mb-2' }" />
          <UFormField name="typeId" :label="t('accountType')" required>
            <USelect v-model="form.typeId" :items="types" :placeholder="t('accountTypeRequired')"
              :icon="icons[form.typeId] || 'i-lucide-layers'" class="w-full" size="lg" />
          </UFormField>
          <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-2 gap-4">
            <UFormField name="name" :label="t('accountName')" required>
              <UInput v-model="form.name" dir="auto" autocomplete="off" class="w-full" size="lg" />
            </UFormField>
            <UFormField name="code" :label="t('code')" required :help="accountId ? undefined : t('codeHint')">
              <UInput v-model="form.code" dir="auto" autocomplete="off" class="w-full" size="lg" />
            </UFormField>
          </UPageGrid>
        </UCard>
        <UCard v-if="rule?.contact" class="bg-elevated" :ui="{ body: 'space-y-5' }">
          <UPageCard variant="naked" icon="i-lucide-phone" :title="t('contactDetails')" />
          <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-2 gap-4">
            <UFormField v-for="key in ['firstPhone','secondPhone','nic','email']" :key="key" :name="key"
              :label="t(key)" :required="key === 'firstPhone'">
              <UInput v-model="contact[key]" dir="auto" class="w-full"
                :inputmode="key.endsWith('Phone') ? 'tel' : key === 'email' ? 'email' : 'text'" />
            </UFormField>
          </UPageGrid>
          <UFormField name="address" :label="t('address')">
            <UTextarea v-model="contact.address" dir="auto" :rows="2" autoresize class="w-full" />
          </UFormField>
        </UCard>
      </UPageList>
      <UCard class="bg-elevated" :ui="{ body: 'space-y-5' }">
        <UPageCard v-if="!accountId" variant="naked" icon="i-lucide-wallet" :title="t('openingBalances')" />
        <UAlert v-if="accountId" variant="soft" icon="i-lucide-info" :title="t('keepBalances')" />
        <UAlert v-else-if="!rule" variant="soft" color="neutral" :title="t('accountTypeRequired')" />
        <UAlert v-else-if="!rule.opening" variant="soft" color="neutral" :title="t('openingUnavailable')" />
        <UAlert v-else-if="!options.currencies.length" variant="soft" color="warning" :title="t('noCurrency')" />
        <template v-else>
          <UAlert variant="soft" :title="t('openingHint')" />
          <UFormField v-for="currency in options.currencies" :key="currency.id" :name="'amount' + currency.id"
            :label="[currency.name, currency.symbol].filter(Boolean).join(' · ')" :hint="currency.main ? t('mainCurrency') : undefined">
            <UInput v-bind="numericField(amounts, currency.id)" autocomplete="off" class="w-full" size="lg" />
          </UFormField>
        </template>
        <USeparator />
        <UAlert v-if="failure" variant="soft" color="error" :title="t(failure)" />
        <UButton type="submit" icon="i-lucide-check" size="lg" block :loading="busy" :label="t(accountId ? 'save' : 'createAccount')" />
        <UButton type="button" block variant="ghost" color="neutral" :label="t('cancel')" :disabled="busy" @click="emit('cancel')" />
      </UCard>
    </UPageGrid>
  </UForm>
</template>
