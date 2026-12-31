<script setup>
import { t } from '../../locale'
defineProps({ busy: String })
const orientation = defineModel({ type: String, required: true })
const emit = defineEmits(['run'])
const actions = [
  ['preview', 'reportPreview', 'eye'], ['print', 'reportPrint', 'printer'],
  ['pdf', 'reportPdf', 'file-text'], ['excel', 'reportExcel', 'file-spreadsheet'],
]
</script>

<template>
  <UCard class="print:hidden" :ui="{ body: 'flex flex-wrap gap-2 items-center p-3 sm:p-3' }">
    <USelect v-model="orientation" class="me-auto" :disabled="!!busy" :aria-label="t('reportPreview')"
      :items="[{ value: 'portrait', label: t('reportPortrait') }, { value: 'landscape', label: t('reportLandscape') }]" />
    <UButton v-for="[key, label, icon] in actions" :key="key" :icon="'i-lucide-' + icon"
      :variant="key === 'preview' ? 'solid' : 'outline'" :disabled="!!busy"
      :loading="busy === key" :label="t(label)" @click="emit('run', key)" />
  </UCard>
</template>
