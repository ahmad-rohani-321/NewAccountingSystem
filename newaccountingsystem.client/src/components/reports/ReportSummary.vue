<script setup>
import { formatCell } from './document'
defineProps({ metrics: Array })
</script>

<template>
  <UPageGrid class="grid-cols-2 sm:grid-cols-3 lg:grid-cols-4 gap-3">
    <UPageCard v-for="(metric, i) in metrics" :key="i" :icon="metric.icon" :title="formatCell(metric.value, metric.kind)"
      :description="metric.label" :ui="{ title: 'text-xl tabular-nums break-all', container: 'p-4 sm:p-4' }">
      <template v-if="metric.detail" #footer><UBadge variant="soft" class="whitespace-normal" :label="metric.detail" /></template>
    </UPageCard>
  </UPageGrid>
</template>
