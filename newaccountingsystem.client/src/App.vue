<script setup>
import { defineAsyncComponent, onMounted, ref } from 'vue'

const CompanySetup = defineAsyncComponent(() => import('./CompanySetup.vue'))

const session = ref(null)
const error = ref('')
const busy = ref(false)

const username = { name: 'userName', type: 'text', label: 'Username', autocomplete: 'username', required: true }
const password = { name: 'password', type: 'password', label: 'Password', autocomplete: 'current-password', required: true }
const loginFields = [
  username,
  password,
  { name: 'rememberMe', type: 'checkbox', label: 'Remember me', defaultValue: false },
]
const setupFields = [
  { name: 'firstName', type: 'text', label: 'First name', autocomplete: 'given-name', required: true },
  { name: 'lastName', type: 'text', label: 'Last name', autocomplete: 'family-name', required: true },
  username,
  { name: 'email', type: 'email', label: 'Email address', autocomplete: 'email', required: true },
  { ...password, autocomplete: 'new-password', help: 'Use 6–128 characters with uppercase, lowercase, a number and a symbol.' },
  { ...password, name: 'confirmPassword', label: 'Confirm password', autocomplete: 'new-password' },
  { name: 'recoveryCode', type: 'password', label: 'Recovery code', inputmode: 'numeric', autocomplete: 'off', help: 'Choose 6–10 digits and keep them safe.', required: true },
]

async function refreshSession() {
  error.value = ''
  try {
    const response = await fetch('/api/auth/session', { cache: 'no-store' })
    if (!response.ok) throw new Error()
    session.value = await response.json()
  } catch {
    session.value = null
    error.value = 'Unable to reach the sign-in service.'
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
    if (response.ok || response.status === 409 || response.status === 401 && action === 'company') {
      await refreshSession()
    } else {
      const result = await response.json().catch(() => null)
      if (response.status === 400 && !result?.message) await refreshSession()
      error.value = result?.message || 'Check your details and try again.'
    }
  } catch {
    error.value = 'Unable to reach the sign-in service.'
  } finally {
    busy.value = false
  }
}

onMounted(refreshSession)
</script>

<template>
  <UApp>
    <UMain class="grid min-h-dvh grid-rows-[1fr_auto_1fr] p-4 sm:p-6">
      <UColorModeSelect aria-label="Theme" class="mb-6 place-self-start justify-self-end" />
      <UContainer class="w-full max-w-md px-0 sm:px-0 lg:px-0">
        <UCard class="bg-elevated shadow-sm" :ui="{ body: 'space-y-5 p-6 sm:p-8' }">
          <UAlert v-if="error && !session?.companyRequired" color="error" variant="soft" :title="error" />
          <CompanySetup v-if="session?.companyRequired" :busy="busy" :failed="!!error"
            @save="submit('company', $event)" @logout="submit('logout')" />
          <template v-else-if="session?.userName">
            <UAlert icon="i-lucide-circle-check" :title="'Signed in as ' + session.userName"
              :description="session.role === 'SuperAdmin' ? 'Super Admin' : session.role" />
            <UButton block :loading="busy" label="Sign out" @click="submit('logout')" />
          </template>
          <UAuthForm
            v-else-if="session"
            :key="session.setupRequired"
            :title="session.setupRequired ? 'Create Super Admin' : 'Sign in'"
            :description="session.setupRequired ? 'Set up your first account' : 'Access your accounting workspace'"
            icon="i-lucide-book-open"
            :fields="session.setupRequired ? setupFields : loginFields"
            :submit="{ label: session.setupRequired ? 'Create account' : 'Sign in' }"
            :loading="busy"
            @submit="submit(session.setupRequired ? 'setup' : 'login', $event.data)"
          />
          <UButton v-else-if="error" block label="Retry" @click="refreshSession" />
          <UProgress v-else aria-label="Checking session" />
        </UCard>
      </UContainer>
    </UMain>
  </UApp>
</template>


