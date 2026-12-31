<script setup>
import { t } from '../../locale'
defineProps({ model: Object, page: Number, count: Number })
</script>

<template>
  <UPageCard variant="naked" class="border-t border-default py-3 text-end"
    :description="[model.company, model.generated, model.reference, count && t('reportPage') + ' ' + page + ' ' + t('reportOf') + ' ' + count].filter(Boolean).join(' · ')" />
</template>
