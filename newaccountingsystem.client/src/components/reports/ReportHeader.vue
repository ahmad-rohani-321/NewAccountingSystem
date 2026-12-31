<script setup>
import { t } from '../../locale'
defineProps({ model: Object })
</script>

<template>
  <UCard variant="subtle" :ui="{ body: 'space-y-4' }">
    <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-2 gap-4 items-center">
      <UUser :name="model.company" :description="model.contacts.join(' · ')" size="xl"
        :avatar="model.logo ? { src: model.logo, alt: model.company, class: 'rounded-md bg-white', ui: { image: 'object-contain' } } : undefined"
        :ui="{ name: 'font-semibold text-lg', description: 'break-words' }" />
      <UPageCard variant="naked" :title="model.title" :description="model.reference"
        :ui="{ title: 'text-primary text-[20pt] leading-tight', container: 'sm:text-end' }" />
    </UPageGrid>
    <USeparator />
    <UPageList class="flex-row flex-wrap gap-2">
      <UBadge v-for="label in model.filters" :key="label" variant="soft" class="whitespace-normal" :label="label" />
      <UBadge color="neutral" variant="outline" :label="t('preparedBy') + ' · ' + model.user" />
      <UBadge color="neutral" variant="outline" :label="model.generated" icon="i-lucide-clock" />
    </UPageList>
  </UCard>
</template>
