<script setup>
import { reactive, ref } from 'vue'
import { useToast } from '#imports'
import { t } from './locale'

const props = defineProps({ company: { type: Object, required: true }, token: String })
const emit = defineEmits(['saved', 'reload'])
const toast = useToast()
const busy = ref(false)
const error = ref('')
const fields = [
  ['name', 'companyName', 200, 'organization', 'companyMissingName'],
  ['address', 'address', 500, 'street-address', 'companyMissingAddress'],
  ['firstPhone', 'companyPhone', 40, 'tel', 'companyMissingPhone'],
  ['secondPhone', 'companySecondPhone', 40, 'tel'],
  ['email', 'email', 254, 'email'],
]
const form = reactive(Object.fromEntries(fields.map(([key]) => [key, props.company[key] || ''])))
form.logo = null

function validate() {
  const errors = []
  for (const [name, , , , required] of fields) {
    if (required && !form[name].trim()) errors.push({ name, message: t(required) })
  }
  const email = document.createElement('input')
  email.type = 'email'
  email.value = form.email.trim()
  if (!email.validity.valid)
    errors.push({ name: 'email', message: t('companyInvalidEmail') })
  if (!form.logo && !props.company.hasLogo) errors.push({ name: 'logo', message: t('companyMissingLogo') })
  if (form.logo && (!form.logo.size || form.logo.size > 1048576 || !['image/png', 'image/jpeg'].includes(form.logo.type)))
    errors.push({ name: 'logo', message: t('companyLogoHint') })
  return errors
}

async function save() {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try {
    const body = new FormData()
    for (const [key] of fields) body.set(key, form[key].trim())
    if (form.logo) body.set('logo', form.logo)
    const response = await fetch('/api/auth/company', {
      method: 'PUT', headers: { 'X-CSRF-TOKEN': props.token }, body,
    })
    if (response.status === 401) return emit('reload')
    if (!response.ok) {
      error.value = response.status === 403 ? 'denied' : response.status === 400 && form.logo ? 'companyLogoHint' : 'companyFailed'
      return
    }
    toast.add({ title: t('companySaved'), color: 'success', icon: 'i-lucide-check' })
    emit('saved')
  } catch { error.value = 'companyFailed' }
  finally { busy.value = false }
}
</script>

<template>
  <UForm :state="form" :validate="validate" :disabled="busy" class="max-w-4xl" @submit="save">
    <UCard class="bg-elevated">
      <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-2 gap-5">
        <UFormField v-for="[key, label, maxlength, autocomplete, required] in fields" :key="key"
          :name="key" :label="t(label)" :required="!!required" :class="{ 'sm:col-span-2': autocomplete !== 'tel' }">
          <UTextarea v-if="key === 'address'" v-model="form.address" :maxlength="maxlength"
            :autocomplete="autocomplete" :rows="3" dir="auto" class="w-full" />
          <UInput v-else v-model="form[key]" :maxlength="maxlength" :autocomplete="autocomplete"
            :type="key === 'name' ? 'text' : autocomplete" :dir="key === 'name' ? 'auto' : 'ltr'" class="w-full" />
        </UFormField>
        <UFormField name="logo" :label="t('companyLogo')" required class="sm:col-span-2">
          <UPageList class="gap-4 sm:flex-row sm:items-center">
            <UAvatar v-if="company.hasLogo && !form.logo" src="/api/panel/logo" :alt="t('companyLogo')"
              class="size-16 rounded-lg ring ring-default" :ui="{ image: 'object-contain' }" />
            <UFileUpload v-model="form.logo" layout="list" accept="image/png,image/jpeg" :label="t('companyLogoHint')"
              class="min-w-0 flex-1" :ui="{ fileLeadingAvatar: 'size-16 rounded-lg [&_img]:object-contain', fileWrapper: 'min-w-0' }" />
          </UPageList>
        </UFormField>
        <UAlert v-if="error" color="error" variant="soft" class="sm:col-span-2" :title="t(error)" />
      </UPageGrid>
      <template #footer>
        <UButton type="submit" icon="i-lucide-save" :label="t('save')" :loading="busy" />
      </template>
    </UCard>
  </UForm>
</template>
