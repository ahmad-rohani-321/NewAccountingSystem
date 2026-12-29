<script setup>
import { computed, reactive, ref } from 'vue'
import { t } from './locale'

const props = defineProps({
  section: { type: String, required: true },
  action: { type: String, required: true },
  token: { type: String, required: true },
  row: Object,
})
const emit = defineEmits(['close', 'saved', 'reload'])
const busy = ref(false)
const error = ref('')
const state = reactive({ name: props.row?.name ?? '', description: props.row?.description ?? '' })
const changingStatus = computed(() => ['activate', 'deactivate'].includes(props.action))
const title = computed(() => props.row ? t(props.action) + ' · ' + t(props.section) : t('add_' + props.section))
function validate() {
  return changingStatus.value || state.name.trim() ? [] : [{ name: 'name', message: t('inventoryNameRequired') }]
}
async function save() {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try {
    const path = '/api/inventory/' + props.section + (props.row ? '/' + props.row.id : '')
    const response = await fetch(path + (changingStatus.value ? '/active' : ''), {
      method: props.row ? 'PUT' : 'POST',
      headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': props.token },
      body: JSON.stringify(changingStatus.value ? props.action === 'activate' : state),
    })
    if (response.status === 401) return emit('reload')
    if (response.ok) return emit('saved')
    const data = await response.json().catch(() => null)
    error.value = data?.error || (response.status === 403 ? 'denied' : 'error')
  } catch { error.value = 'error' }
  finally { busy.value = false }
}
</script>

<template>
  <UModal :open="true" :title="title" :dismissible="!busy" :close="!busy"
    @update:open="!$event && !busy && emit('close')">
    <template #body>
      <UForm :state="state" :disabled="busy" :validate="validate" class="space-y-5" @submit="save">
        <UAlert v-if="changingStatus" icon="i-lucide-power" :title="state.name" :description="t('inventoryConfirm')"
          :color="row.isActive ? 'warning' : 'primary'" variant="soft" />
        <template v-else>
          <UFormField name="name" :label="t('name')" required>
            <UInput v-model="state.name" autofocus dir="auto" class="w-full" @input="error = ''" />
          </UFormField>
          <UFormField name="description" :label="t('description')">
            <UTextarea v-model="state.description" dir="auto" :rows="3" autoresize class="w-full" />
          </UFormField>
        </template>
        <UAlert v-if="error" color="error" variant="soft" :title="t(error)" />
        <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-2 gap-3">
          <UButton type="submit" block :loading="busy" :color="action === 'deactivate' ? 'error' : 'primary'"
            :label="changingStatus ? t(action) : t('save')" />
          <UButton type="button" block color="neutral" variant="outline" :disabled="busy" :label="t('cancel')" @click="emit('close')" />
        </UPageGrid>
      </UForm>
    </template>
  </UModal>
</template>
