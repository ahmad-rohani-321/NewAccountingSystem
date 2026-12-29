<script setup>
import { computed, reactive, ref, watch } from 'vue'
import { useToast } from '#imports'
import { t } from './locale'

const props = defineProps({ panel: Object, session: Object, display: Function })
const emit = defineEmits(['reload'])
const toast = useToast()
const fields = ['firstName', 'lastName', 'userName', 'email']
const details = reactive(Object.fromEntries(fields.map(key => [key, props.panel.profile[key] || ''])))
const secrets = reactive({ currentPassword: '', password: '', confirmPassword: '' })
const file = ref(null)
const remove = ref(false)
const busy = ref('')
const errors = reactive({ profile: '', password: '' })
const photo = computed(() => props.panel.profile.profilePhoto)
const avatar = computed(() => photo.value && !remove.value ? '/api/profile/photo/' + photo.value : undefined)
const groups = computed(() => props.panel.categories.map(group => ({
  label: t(group.name), keys: group.keys, value: group.name,
})))
const page = ref(1)
const history = ref({ rows: [], total: 0 })
const loading = ref(false)
const failed = ref(false)
const columns = computed(() => ['date', 'action', 'details'].map(key => ({
  accessorKey: key, header: t(key), cell: ({ getValue }) => props.display(key, getValue()),
})))
let request = 0
async function load() {
  const ticket = ++request
  loading.value = true
  failed.value = false
  try {
    const response = await fetch('/api/profile/activity?page=' + page.value)
    if (response.status === 401) emit('reload')
    if (!response.ok) throw new Error()
    const result = await response.json()
    if (request === ticket) history.value = result
  } catch {
    if (request === ticket) failed.value = true
  } finally {
    if (request === ticket) loading.value = false
  }
}
watch(page, load, { immediate: true })
watch(file, value => {
  if (value) remove.value = false
  errors.profile = ''
})

async function save(kind) {
  if (busy.value) return
  errors[kind] = ''
  const headers = { 'X-CSRF-TOKEN': props.session.csrfToken }
  let body
  if (kind === 'password') {
    if (secrets.password !== secrets.confirmPassword) return errors.password = 'passwordMismatch'
    body = JSON.stringify(secrets)
    headers['Content-Type'] = 'application/json'
  } else {
    body = new FormData()
    for (const key of fields) body.set(key, details[key].trim())
    if (file.value) {
      if (file.value.size > 500000 || !/\.(png|jpe?g)$/i.test(file.value.name)) return errors.profile = 'itemImage'
      body.set('photo', file.value)
    }
    body.set('removePhoto', String(remove.value))
  }
  busy.value = kind
  try {
    const response = await fetch(kind === 'password' ? '/api/profile/password' : '/api/profile', { method: 'POST', headers, body })
    if (!response.ok) {
      if (response.status === 401) emit('reload')
      const result = await response.json().catch(() => null)
      errors[kind] = result?.error || ({ 400: 'invalid', 409: 'duplicate', 413: 'itemImage' })[response.status] || 'error'
      return
    }
    if (kind === 'profile') {
      file.value = null
      remove.value = false
      for (const key of fields) details[key] = details[key].trim()
    }
    toast.add({ title: t('saved'), color: 'success' })
    if (page.value === 1) load()
    else page.value = 1
    emit('reload')
  } catch {
    errors[kind] = 'error'
  } finally {
    if (kind === 'password') for (const key of Object.keys(secrets)) secrets[key] = ''
    busy.value = ''
  }
}
</script>

<template>
  <UPageGrid class="items-start md:grid-cols-1 lg:grid-cols-3">
    <UPageCard class="lg:col-span-2" :title="t('editProfile')" icon="i-lucide-user-round">
      <UForm :state="details" class="grid gap-4 sm:grid-cols-2" :disabled="!!busy" @submit="save('profile')">
        <UUser class="min-w-0" size="3xl" :name="panel.profile.name" :description="t(session.role)"
          :avatar="{ src: avatar, alt: panel.profile.name }" />
        <UFormField :label="t('profilePicture')" :help="t('itemImage')">
          <UFileUpload v-model="file" accept="image/png,image/jpeg" :label="t('profilePicture')" class="min-h-24" />
          <UButton v-if="photo && !file" variant="link" color="neutral" size="sm" class="px-0"
            :label="t(remove ? 'cancel' : 'removePicture')" @click="remove = !remove" />
        </UFormField>
        <UFormField v-for="key in fields" :key="key" :label="t(key)" :name="key" required>
          <UInput v-model="details[key]" :name="key" dir="auto" class="w-full" required
            :type="key === 'email' ? 'email' : 'text'" :maxlength="key === 'email' ? 254 : 100" />
        </UFormField>
        <UAlert v-if="errors.profile" class="sm:col-span-2" color="error" variant="soft" :title="t(errors.profile)" />
        <UButton class="justify-self-start" type="submit" :loading="busy === 'profile'" :label="t('save')" />
      </UForm>
    </UPageCard>
    <UPageCard :title="t('changePassword')" :description="t('profilePasswordRule')" icon="i-lucide-lock">
      <UForm :state="secrets" class="space-y-4" :disabled="!!busy" @submit="save('password')">
        <UFormField v-for="key in Object.keys(secrets)" :key="key" :name="key" required
          :label="t(key === 'password' ? 'newPassword' : key)">
          <UInput v-model="secrets[key]" :name="key" type="password" required class="w-full"
            :autocomplete="key === 'currentPassword' ? 'current-password' : 'new-password'"
            :minlength="key === 'currentPassword' ? 1 : 8" :maxlength="128" />
        </UFormField>
        <UAlert v-if="errors.password" color="error" variant="soft" :title="t(errors.password)" />
        <UButton type="submit" variant="soft" :loading="busy === 'password'" :label="t('changePassword')" />
      </UForm>
    </UPageCard>
    <UPageCard class="min-w-0 lg:col-span-2" :title="t('personalActivity')" icon="i-lucide-history">
      <UButton v-if="failed" variant="soft" :label="t('retry')" @click="load" />
      <UTable v-else :data="history.rows" :columns="columns" :loading="loading" :empty="t('empty')"
        :ui="{ th: 'text-start bg-muted', td: 'text-start max-w-72 whitespace-normal break-words' }" />
      <UPagination v-if="history.total > 10" v-model:page="page" :total="history.total" :items-per-page="10"
        :sibling-count="0" :show-edges="false" size="sm" />
    </UPageCard>
    <UPageCard :title="t('permissions')" :description="t('role') + ' · ' + t(session.role)">
      <UBadge v-if="session.role === 'SuperAdmin'" variant="subtle" :label="t('unrestricted')" />
      <UAccordion v-if="groups.length" :items="groups">
        <template #body="{ item }">
          <UBadge v-for="key in item.keys" :key="key" class="me-1 mb-1 whitespace-normal" color="neutral" variant="soft" :label="t(key)" />
        </template>
      </UAccordion>
      <UAlert v-else variant="soft" color="neutral" :title="t('empty')" />
    </UPageCard>
  </UPageGrid>
</template>
