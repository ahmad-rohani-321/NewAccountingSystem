<script setup>
defineProps({ model: Object })
</script>

<template>
  <UPageGrid class="grid-cols-3 sm:grid-cols-3 lg:grid-cols-3 gap-4 pt-10">
    <UPageCard v-for="(label, i) in model.signatures" :key="label" variant="naked"
      class="border-t border-muted py-3 text-center" :title="label" :description="!i ? model.user : ''" />
  </UPageGrid>
</template>
