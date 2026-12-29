<script setup>
import { computed, ref } from 'vue'
import { useToast } from '#imports'
import { t } from './locale'

const props = defineProps({ token: { type: String, required: true }, setupOnly: Boolean })
const emit = defineEmits(['reload'])
const actions = [
  { key: 'Download', icon: 'i-lucide-database-backup', color: 'primary' },
  { key: 'Restore', icon: 'i-lucide-archive-restore', color: 'primary' },
  { key: 'Reset', icon: 'i-lucide-database-zap', color: 'error' },
]
const toast = useToast()
const action = ref()
const password = ref('')
const confirmation = ref('')
const file = ref(null)
const busy = ref(false)
const error = ref('')
const legacy = computed(() => !props.setupOnly && /\.zip$/i.test(file.value?.name || ''))

function close() {
  if (busy.value) return
  action.value = null
  password.value = confirmation.value = error.value = ''
  file.value = null
}

async function submit() {
  if (busy.value) return
  const key = action.value.key
  const data = new FormData()
  error.value = ''
  if (key === 'Download') {
    if (!password.value.trim() || password.value.length < 12) return error.value = 'backupRule'
    if (password.value !== confirmation.value) return error.value = 'backupMismatch'
  }
  if (key === 'Restore') {
    if (!file.value?.size || file.value.size > 512 * 1024 ** 2 ||
      (!legacy.value && !/\.asbackup$/i.test(file.value.name))) return error.value = 'backupFile'
    data.set('file', file.value)
  }
  if (!legacy.value) data.set('password', password.value)
  busy.value = true
  try {
    const response = await fetch('/api/DataBackup/' + (props.setupOnly ? 'RestoreSetup' : key), {
      method: 'POST', headers: { 'X-CSRF-TOKEN': props.token }, body: data,
    })
    if (!response.ok) {
      if ([401, 403].includes(response.status)) emit('reload')
      const result = await response.json().catch(() => null)
      error.value = result?.error || (response.status === 413 ? 'backupFile' : 'backupFailed')
      return
    }
    if (key !== 'Download') {
      window.location.replace(key === 'Reset' ? '/setup' : '/login')
      return
    }
    const link = document.createElement('a')
    link.href = URL.createObjectURL(await response.blob())
    link.download = response.headers.get('content-disposition')?.match(/AccountingSystem-backup-[\d-]+\.asbackup/)?.[0] || 'AccountingSystem.asbackup'
    link.click()
    setTimeout(() => URL.revokeObjectURL(link.href), 60000)
    toast.add({ title: t('backupReady'), color: 'success' })
    busy.value = false
    close()
  } catch {
    error.value = 'backupFailed'
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <UButton v-if="setupOnly" block variant="link" class="mt-4" :icon="actions[1].icon"
    :label="t('backupRestoreAction')" @click="action = actions[1]" />
  <UPageGrid v-else>
    <UPageCard v-for="item in actions" :key="item.key" :icon="item.icon"
      :title="t('backup' + item.key + 'Action')" :description="t('backup' + item.key + 'Hint')">
      <template #footer>
        <UButton :color="item.color" :variant="item.key === 'Download' ? 'solid' : 'soft'"
          :label="t('backup' + item.key + 'Action')" @click="action = item" />
      </template>
    </UPageCard>
  </UPageGrid>
  <UModal v-if="action" :open="true" :dismissible="!busy" :close="!busy"
    :title="t('backup' + action.key + 'Action')" :description="t('backup' + action.key + 'Hint')"
    @update:open="close">
    <template #body>
      <UForm class="space-y-5" :state="{ password, confirmation, file }" @submit="submit">
        <UFormField v-if="action.key === 'Restore'" required :label="t('backupFile')">
          <UFileUpload v-model="file" :disabled="busy" :label="setupOnly ? '.asbackup' : '.asbackup / .zip'"
            :accept="setupOnly ? '.asbackup' : '.asbackup,.zip'" class="min-h-28" />
        </UFormField>
        <UFormField v-if="!legacy" required :label="t(action.key === 'Reset' ? 'adminPassword' : 'backupSecret')">
          <UInput v-model="password" type="password" class="w-full" required :disabled="busy"
            :maxlength="action.key === 'Reset' ? undefined : 128"
            :autocomplete="action.key === 'Reset' ? 'current-password' : 'new-password'" />
        </UFormField>
        <UFormField v-if="action.key === 'Download'" required :label="t('confirmPassword')">
          <UInput v-model="confirmation" type="password" autocomplete="new-password" class="w-full" required :maxlength="128" :disabled="busy" />
        </UFormField>
        <UAlert v-else color="warning" variant="soft" :title="t(action.key === 'Reset' ? 'resetWarning' : 'restoreWarning')" />
        <UAlert v-if="error" color="error" variant="soft" :title="t(error)" />
        <UContainer class="flex flex-wrap justify-end gap-2">
          <UButton color="neutral" variant="outline" :disabled="busy" :label="t('cancel')" @click="close" />
          <UButton type="submit" :loading="busy" :color="action.color" :label="t('backup' + action.key + 'Action')" />
        </UContainer>
      </UForm>
    </template>
  </UModal>
</template>
