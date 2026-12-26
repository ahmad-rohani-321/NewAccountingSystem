<script setup>
import { computed, reactive, ref } from 'vue'
import { rtl, t } from './locale'

const props = defineProps({ user: Object, panel: Object, busy: Boolean, error: String })
const emit = defineEmits(['close', 'save'])
const state = reactive({ ...props.user, grants: [...props.user.grants] })
const confirmation = ref('')
const mismatch = computed(() => !state.id && confirmation.value !== state.password)

function submit() {
  if (!state.id && (!confirmation.value || mismatch.value)) return
  emit('save', state)
}
const profile = !state.id || props.panel.grants.includes('editUser')
const assign = props.panel.grants.includes('assign')
const roles = computed(() => props.panel.roles.map(value => ({ label: t(value), value })))
const fields = ['firstName', 'lastName', 'userName', 'email']
const title = computed(() => t(!state.id ? 'createUser' : profile ? 'editUser' : 'assign'))
const dependencies = { editSettings: 'settings', createUser: 'users', editUser: 'users', assign: 'users' }
function update(key, enabled) {
  const grants = new Set(state.grants)
  if (enabled) {
    grants.add(key)
    if (dependencies[key]) grants.add(dependencies[key])
  } else {
    grants.delete(key)
    for (const child of Object.keys(dependencies)) if (dependencies[child] === key) grants.delete(child)
  }
  state.grants = [...grants]
}
</script>

<template>
  <USlideover :open="true" :side="rtl ? 'left' : 'right'" :title="title" :dismissible="!busy"
    :ui="{ content: 'max-w-lg' }" @update:open="!$event && !busy && emit('close')">
    <template #body>
      <UForm id="user-editor" :state="state" class="space-y-5" :disabled="busy" @submit="submit">
        <UUser v-if="!profile" :name="state.userName" :description="t(state.role)" />
        <UPageGrid v-else class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-2 gap-4">
          <UFormField v-for="key in fields" :key="key" :name="key" required :label="t(key)">
            <UInput v-model="state[key]" :type="key === 'email' ? 'email' : 'text'" required dir="auto"
              :maxlength="key === 'email' ? 254 : 100" :pattern="key === 'userName' ? '[a-zA-Z0-9._@+\\-]+' : undefined" class="w-full" />
          </UFormField>
          <UFormField name="role" :label="t('role')" required :class="{ 'sm:col-span-2': !state.id }">
            <USelect v-model="state.role" class="w-full" :items="roles" />
          </UFormField>
          <USwitch v-if="state.id" v-model="state.isActive" class="self-end py-2" :label="t(state.isActive ? 'active' : 'inactive')" />
          <UFormField v-if="!state.id" name="password" :label="t('password')" required class="sm:col-span-2"
            :help="'8–128 · ' + t('passwordHelp')">
            <UInput v-model="state.password" type="password" dir="auto" autocomplete="new-password" required
              minlength="8" maxlength="128" class="w-full" />
          </UFormField>
          <UFormField v-if="!state.id" name="confirmPassword" :label="t('confirmPassword')" required
            class="sm:col-span-2" :error="confirmation && mismatch ? t('passwordMismatch') : undefined">
            <UInput v-model="confirmation" type="password" dir="auto" autocomplete="new-password" required
              minlength="8" maxlength="128" class="w-full" />
          </UFormField>
        </UPageGrid>
        <template v-if="assign">
          <USeparator :label="t('permissions')" />
          <UCard v-for="group in panel.categories" :key="group.name" :ui="{ body: 'space-y-3 p-4 sm:p-4' }">
            <UBadge variant="subtle" :label="t(group.name)" />
            <UCheckbox v-for="key in group.keys" :key="key" :label="t(key)" :model-value="state.grants.includes(key)"
              @update:model-value="update(key, $event)" />
          </UCard>
        </template>
      </UForm>
    </template>
    <template #footer>
      <UContainer class="space-y-3 px-0 sm:px-0 lg:px-0">
        <UAlert v-if="error" color="error" variant="soft" :title="t(error)" />
        <UButton type="submit" form="user-editor" block :label="title === t('createUser') ? title : t('save')" :loading="busy" />
        <UButton block color="neutral" variant="ghost" :disabled="busy" :label="t('cancel')" @click="emit('close')" />
      </UContainer>
    </template>
  </USlideover>
</template>
