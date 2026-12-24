<script setup>
import { computed, reactive, ref } from 'vue'

const props = defineProps({ busy: Boolean, failed: Boolean })
const emit = defineEmits(['save', 'logout'])
const languages = [
  { label: 'English', value: 'en' },
  { label: 'پښتو', value: 'ps' },
  { label: 'دری', value: 'fa' },
]
const preferred = navigator.language.split('-')[0]
const language = ref(languages.some(item => item.value === preferred) ? preferred : 'en')
const labels = {
  en: {
    title: 'Company information', name: 'Company name', address: 'Address',
    firstPhone: 'Primary phone', secondPhone: 'Second phone', email: 'Company email',
    logo: 'Company logo', choose: 'Choose a PNG or JPEG up to 1 MB',
    save: 'Save and continue', logout: 'Sign out', language: 'Language',
    error: 'Could not save. Check your company details and try again.',
  },
  ps: {
    title: 'د شرکت معلومات', name: 'د شرکت نوم', address: 'پته',
    firstPhone: 'د ټیلیفون لومړۍ شمېره', secondPhone: 'د ټیلیفون دویمه شمېره', email: 'د شرکت برېښنالیک',
    logo: 'د شرکت لوګو', choose: 'تر ۱ مېګابایټ پورې د PNG یا JPEG انځور وټاکئ',
    save: 'خوندي کړئ او دوام ورکړئ', logout: 'وتل', language: 'ژبه',
    error: 'معلومات خوندي نه شول. د شرکت معلومات وګورئ او بیا هڅه وکړئ.',
  },
  fa: {
    title: 'معلومات شرکت', name: 'نام شرکت', address: 'آدرس',
    firstPhone: 'شماره تماس اول', secondPhone: 'شماره تماس دوم', email: 'ایمیل شرکت',
    logo: 'لوگوی شرکت', choose: 'یک تصویر PNG یا JPEG تا ۱ مگابایت انتخاب کنید',
    save: 'ذخیره و ادامه', logout: 'خروج', language: 'زبان',
    error: 'ذخیره نشد. معلومات شرکت را بررسی کنید و دوباره تلاش کنید.',
  },
}
const t = computed(() => labels[language.value])
const fields = [
  { name: 'name', autocomplete: 'organization', maxlength: 200 },
  { name: 'address', autocomplete: 'street-address', maxlength: 500 },
  { name: 'firstPhone', type: 'tel', autocomplete: 'tel', maxlength: 40 },
  { name: 'secondPhone', type: 'tel', maxlength: 40 },
  { name: 'email', type: 'email', autocomplete: 'email', maxlength: 254 },
]
const state = reactive({ name: '', address: '', firstPhone: '', secondPhone: '', email: '', logo: null })
const invalidLogo = computed(() => state.logo && (state.logo.size > 1048576 ||
  !['image/jpeg', 'image/png'].includes(state.logo.type)))

function save() {
  if (props.busy || invalidLogo.value || !state.name.trim()) return
  const data = new FormData()
  for (const field of fields) data.set(field.name, state[field.name].trim())
  if (state.logo) data.set('logo', state.logo)
  emit('save', data)
}
</script>

<template>
  <UForm :state="state" :dir="language === 'en' ? 'ltr' : 'rtl'" :lang="language" class="space-y-4" @submit="save">
    <USelect v-model="language" :items="languages" :aria-label="t.language" icon="i-lucide-languages" />
    <UPageCard variant="naked" icon="i-lucide-building-2" :title="t.title" />
    <UFormField v-for="field in fields" :key="field.name" :name="field.name"
      :label="t[field.name]" :required="field.name === 'name'">
      <UInput v-model="state[field.name]" v-bind="field" class="w-full" :required="field.name === 'name'" />
    </UFormField>
    <UFormField name="logo" :label="t.logo" :error="invalidLogo ? t.choose : undefined">
      <UFileUpload v-model="state.logo" accept="image/png,image/jpeg" :label="t.choose" class="min-h-24" />
    </UFormField>
    <UAlert v-if="failed" color="error" variant="soft" :title="t.error" />
    <UButton type="submit" block :loading="busy" :disabled="!!invalidLogo || !state.name.trim()" :label="t.save" />
    <UButton type="button" block variant="ghost" color="neutral" :disabled="busy" :label="t.logout" @click="emit('logout')" />
  </UForm>
</template>
