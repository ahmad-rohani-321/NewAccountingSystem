<script setup>
const fields = [
  {
    name: 'email',
    type: 'email',
    label: 'Email address',
    placeholder: 'you@company.com',
    autocomplete: 'username',
    required: true,
  },
  {
    name: 'password',
    type: 'password',
    label: 'Password',
    placeholder: 'Enter your password',
    autocomplete: 'current-password',
    required: true,
  },
]
</script>

<template>
  <UApp>
    <UMain class="grid min-h-dvh grid-rows-[1fr_auto_1fr] p-4 sm:p-6">
      <UColorModeSelect aria-label="Theme" class="mb-6 place-self-start justify-self-end" />
      <UContainer class="w-full max-w-md px-0 sm:px-0 lg:px-0">
        <UCard class="bg-elevated shadow-sm" :ui="{ body: 'p-6 sm:p-8' }">
          <UAuthForm
            title="Sign in"
            description="Access your accounting workspace"
            icon="i-lucide-book-open"
            :fields="fields"
            :submit="{ label: 'Sign in' }"
          />
        </UCard>
      </UContainer>
    </UMain>
  </UApp>
</template>
