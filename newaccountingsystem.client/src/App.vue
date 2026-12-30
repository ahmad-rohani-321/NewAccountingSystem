<script setup>
import { computed, defineAsyncComponent, onMounted, onUnmounted, ref, watchEffect } from 'vue'
import { useRouter } from '#imports'
import { sectionPaths, sessionRedirect } from './routes'

import { applySettings, language, languages } from './preferences'
import { localized, t, uiLocale } from './locale'

const session = ref(null)
const router = useRouter()
const removeGuard = router.beforeEach(to => {
  const redirect = sessionRedirect(session.value, to)
  if (redirect) return { ...redirect, replace: true }
})
onUnmounted(removeGuard)
const AdminPanel = defineAsyncComponent(() => import('./AdminPanel.vue'))
const BackupRestore = defineAsyncComponent(() => import('./BackupRestore.vue'))
watchEffect(() => {
  document.documentElement.dir = uiLocale.value.dir
  document.documentElement.lang = uiLocale.value.code
  const name = router.currentRoute.value.name
  document.title = session.value?.userName && Object.hasOwn(sectionPaths, name)
    ? t(name) + ' · ' + t('work') : t('signIn')
})

const SettingsSetup = defineAsyncComponent(() => import('./SettingsSetup.vue'))
const CompanySetup = defineAsyncComponent(() => import('./CompanySetup.vue'))


const error = ref('')
const busy = ref(false)

const username = { name: 'userName', type: 'text', dir: 'auto', autocomplete: 'username', required: true }
const password = { name: 'password', type: 'password', dir: 'auto', autocomplete: 'current-password', required: true }
const loginFields = [
  username,
  password,
  { name: 'rememberMe', type: 'checkbox', defaultValue: false },
]
const setupFields = [
  { name: 'firstName', type: 'text', dir: 'auto', autocomplete: 'given-name', required: true },
  { name: 'lastName', type: 'text', dir: 'auto', autocomplete: 'family-name', required: true },
  username,
  { name: 'email', type: 'email', dir: 'auto', autocomplete: 'email', required: true },
  { ...password, autocomplete: 'new-password', help: true },
  { ...password, name: 'confirmPassword', autocomplete: 'new-password' },
  { name: 'recoveryCode', type: 'password', dir: 'auto', inputmode: 'numeric', autocomplete: 'off', required: true },
]

const authenticated = computed(() => session.value?.userName && !session.value.companyRequired && !session.value.settingsRequired)
const fields = computed(() => (session.value?.setupRequired ? setupFields : loginFields).map(field => ({
  ...field, label: t(field.name),
  // The eye follows the form direction, while the text follows the typed value.
  ui: field.type === 'password' ? { base: 'px-10' } : undefined,
  help: field.name === 'recoveryCode' ? t('recoveryHelp') : field.help ? '6–128 · ' + t('passwordHelp') : undefined,
})))

async function refreshSession(loggedOut = false) {
  error.value = ''
  try {
    const response = await fetch('/api/auth/session', { cache: 'no-store' })
    if (!response.ok) throw new Error()
    session.value = await response.json()
    const redirect = sessionRedirect(session.value, router.currentRoute.value)
    if (redirect) await router.replace(loggedOut === true ? { name: 'login' } : redirect)
    if (!session.value.setupRequired && !session.value.companyRequired && !session.value.settingsRequired) applySettings(session.value)
  } catch {
    session.value = null
    error.value = t('error')
  }
}

async function submit(action, data = {}) {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try {
    const headers = { 'X-CSRF-TOKEN': session.value.csrfToken }
    const multipart = data instanceof FormData
    if (!multipart) headers['Content-Type'] = 'application/json'
    const response = await fetch('/api/auth/' + action, {
      method: 'POST',
      headers,
      body: multipart ? data : JSON.stringify(data),
    })
    if (response.ok || response.status === 409 || (response.status === 401 && action !== 'login')) {
      await refreshSession(action === 'logout' && response.ok)
    } else {
      const result = await response.json().catch(() => null)
      if (response.status === 400 && !result?.message) await refreshSession()
      error.value = t(response.status === 401
        ? (result?.message?.includes('inactive') ? 'inactiveLogin' : 'badLogin')
        : response.status === 400 ? 'invalid' : 'error')
    }
  } catch {
    error.value = t('error')
  } finally {
    busy.value = false
  }
}

function syncSession() {
  if (authenticated.value && !busy.value) refreshSession()
}

onMounted(() => {
  refreshSession()
  window.addEventListener('focus', syncSession)
})
onUnmounted(() => window.removeEventListener('focus', syncSession))
</script>

<template>
  <UApp :locale="uiLocale">
    <AdminPanel v-if="authenticated && Object.hasOwn(sectionPaths, router.currentRoute.value.name)" :key="session.userName" :session="session" :logout-error="error"
      @logout="submit('logout')" @reload="refreshSession" />
    <UMain v-else class="grid min-h-dvh grid-rows-[1fr_auto_1fr] p-4 sm:p-6">
      <UColorModeSelect :aria-label="t('theme')" class="mb-6 place-self-start justify-self-end" />
      <UContainer class="w-full max-w-md px-0 sm:px-0 lg:px-0">
        <UCard class="bg-elevated shadow-sm" :ui="{ body: 'space-y-5 p-6 sm:p-8' }">
          <UFormField v-if="session?.setupRequired" :label="t('language')">
            <USelect v-model="language" :items="languages" icon="i-lucide-languages"
              class="w-full" :disabled="busy" :aria-label="t('language')" @update:model-value="error = ''" />
          </UFormField>
          <UAlert v-if="error && !session?.companyRequired && !session?.settingsRequired" color="error" variant="soft" :title="error" />
          <CompanySetup v-if="session?.companyRequired" :busy="busy" :failed="!!error"
            @save="submit('company', $event)" @logout="submit('logout')" />
          <SettingsSetup v-else-if="session?.settingsRequired" :settings="session.settings" :busy="busy"
            :token="session.csrfToken" :failed="!!error" @reload="refreshSession"
            @save="submit('settings', $event)" @logout="submit('logout')" />

          <UAuthForm
            v-else-if="session"
            :key="session.setupRequired"
            :title="t(session.setupRequired ? 'setup' : 'signIn')"
            :description="t(session.setupRequired ? 'initial' : 'access')"
            icon="i-lucide-book-open"
            :fields="fields"
            :submit="{ label: localized(session.setupRequired ? 'create' : 'signIn', language, 'login') }"
            :loading="busy"
            @submit="submit(session.setupRequired ? 'setup' : 'login', $event.data)"
          />
          <UButton v-else-if="error" block :label="t('retry')" @click="refreshSession" />
          <UProgress v-else :aria-label="t('loading')" />
          <BackupRestore v-if="session?.setupRequired && !session.userName" setup-only
            :token="session.csrfToken" @reload="refreshSession" />
        </UCard>
      </UContainer>
    </UMain>
  </UApp>
</template>
