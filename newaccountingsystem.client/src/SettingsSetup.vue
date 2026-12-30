<script setup>
import { computed, defineAsyncComponent, reactive, ref, watch } from 'vue'
import { t as translate } from './locale'
import { language, languageCodes } from './preferences'

const CurrencySettings = defineAsyncComponent(() => import('./CurrencySettings.vue'))
const props = defineProps({ settings: { type: Object, required: true }, token: String, busy: Boolean, failed: Boolean, editing: Boolean, readonly: Boolean })
const emit = defineEmits(['save', 'logout', 'reload'])
const currencyBusy = ref(false)
const state = reactive({ ...props.settings })
if (!props.editing) {
  state.systemLanguage = Object.keys(languageCodes).find(code => languageCodes[code] === language.value) ?? state.systemLanguage
}
const locale = ref(language.value)
watch(() => props.settings, (next, previous) => {
  if (JSON.stringify(next) === JSON.stringify(previous)) return
  Object.assign(state, next)
  locale.value = language.value
})
const copy = {
  en: {
    title: 'System and invoice settings', systemLanguage: 'System language', invoiceLanguage: 'Invoice language',
    systemDate: 'System calendar', invoiceDate: 'Invoice calendar', saleInvoicePrintPageType: 'Sales invoice paper size',
    gregorian: 'Gregorian', hijri: 'Hijri (Afghan Solar)', thermal: 'Thermal',
    save: 'Finish setup', logout: 'Sign out', error: 'Could not save settings. Please try again.',
  },
  ps: {
    title: 'د سیسټم او بل تنظیمات', systemLanguage: 'د سیسټم ژبه', invoiceLanguage: 'د بل ژبه',
    systemDate: 'د سیسټم جنتري', invoiceDate: 'د بل جنتري', saleInvoicePrintPageType: 'د فروش د بل د کاغذ اندازه',
    gregorian: 'میلادي', hijri: 'لمریزه هجري', thermal: 'حرارتي',
    save: 'تنظیمات ثبت کړئ', logout: 'وتل', error: 'تنظیمات ثبت نه سول. بیا ځلي کوښښ وکړئ.',
  },
  fa: {
    title: 'تنظیمات سیستم و بل', systemLanguage: 'زبان سیستم', invoiceLanguage: 'زبان بل',
    systemDate: 'تقویم سیستم', invoiceDate: 'تقویم بل', saleInvoicePrintPageType: 'اندازهٔ کاغذ بل فروش',
    gregorian: 'میلادی', hijri: 'هجری شمسی افغانستان', thermal: 'حرارتی',
    save: 'تکمیل تنظیمات', logout: 'خروج', error: 'تنظیمات ذخیره نشد. دوباره تلاش کنید.',
  },
}
const t = computed(() => copy[locale.value])
const languages = [
  { value: 'En', label: 'English' },
  { value: 'Ps', label: 'پښتو (Pashto)' },
  { value: 'Dr', label: 'دری (Dari)' },
]
const fields = computed(() => {
  const dates = [{ value: 'GREG', label: t.value.gregorian }, { value: 'HJ', label: t.value.hijri }]
  return [
    { name: 'systemLanguage', items: languages },
    { name: 'invoiceLanguage', items: languages },
    { name: 'systemDate', items: dates },
    { name: 'invoiceDate', items: dates },
    { name: 'saleInvoicePrintPageType', items: [
      { value: 'A4', label: 'A4' }, { value: 'A5', label: 'A5' }, { value: 'Thermal', label: t.value.thermal },
    ] },
  ]
})

function select(name, value) {
  state[name] = value
  if (name === 'systemLanguage') locale.value = languageCodes[value]
}
</script>

<template>
  <UForm id="system-settings" :state="state" :dir="locale === 'en' ? 'ltr' : 'rtl'" :lang="locale" class="space-y-4"
    @submit="emit('save', state)">
    <UPageCard variant="naked" icon="i-lucide-settings" :title="t.title" />
    <UFormField v-for="field in fields" :key="field.name" :name="field.name" :label="t[field.name]" required>
      <USelect :model-value="state[field.name]" :items="field.items" class="w-full" :disabled="busy || readonly"
        @update:model-value="select(field.name, $event)" />
    </UFormField>
    <UButton v-if="editing && !readonly" type="submit" block :label="translate('save')" :loading="busy" />
  </UForm>
  <UAlert v-if="failed" color="error" variant="soft" :title="t.error" />
  <template v-if="!editing">
    <USeparator />
    <CurrencySettings :setup-locale="locale" :token="token" :editable="!busy"
      @busy="currencyBusy = $event" @reload="emit('reload')" />
    <UButton type="submit" form="system-settings" block :label="t.save" :loading="busy" :disabled="currencyBusy" />
    <UButton type="button" block variant="ghost" color="neutral" :disabled="busy || currencyBusy" :label="t.logout" @click="emit('logout')" />
  </template>
</template>

