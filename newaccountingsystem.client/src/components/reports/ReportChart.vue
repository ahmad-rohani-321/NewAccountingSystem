<script setup>
import { computed } from 'vue'
import { formatCell } from './document'
import { t } from '../../locale'

const props = defineProps({ title: String, kind: String, rows: Array, categories: Array })
const batches = computed(() => {
  const size = Math.max(3, Math.floor(24 / Math.max(1, props.categories.length)))
  return Array.from({ length: Math.ceil(props.rows.length / size) }, (_, i) => props.rows.slice(i * size, i * size + size))
})
</script>

<template>
  <UCard class="min-w-0 overflow-hidden bg-elevated" :ui="{ body: 'overflow-x-auto' }">
    <template #header><UPageCard :title="title" variant="naked" icon="i-lucide-chart-column" /></template>
    <UChart v-for="(batch, index) in batches" :key="index" type="bar" index="label" :data="batch" :categories="categories"
      :format="value => formatCell(value, kind)" :aria-label="title" :transition="false" :height="310"
      :style="{ minWidth: Math.max(300, batch.length * Math.max(62, categories.length * 22)) + 'px' }" />
    <UAlert v-if="!rows.length" color="neutral" variant="soft" :title="t('empty')" />
  </UCard>
</template>
