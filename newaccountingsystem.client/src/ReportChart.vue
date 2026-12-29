<script setup>
import { reportNumber } from './reportFormat'
import { t } from './locale'

defineProps({ title: String, rows: Array, categories: Array })
</script>

<template>
  <UCard class="min-w-0 overflow-hidden bg-elevated" :ui="{ body: 'overflow-x-auto' }">
    <template #header><UPageCard :title="t(title)" variant="naked" icon="i-lucide-chart-column" /></template>
    <UChart v-if="rows.length && categories.length" type="bar" index="label" :data="rows" :categories="categories"
      :format="reportNumber" :aria-label="t(title)" :transition="false" :height="310"
      :style="{ minWidth: Math.max(300, rows.length * Math.max(100, categories.length * 22)) + 'px' }" />
    <UAlert v-else color="neutral" variant="soft" :title="t('empty')" />
  </UCard>
</template>
