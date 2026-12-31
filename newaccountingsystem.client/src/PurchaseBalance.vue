<script setup>
import { money } from './numberFormat'
import { ref, watch } from 'vue'
import { language } from './preferences'
import { amountWords } from './amountWords'
import { t } from './locale'

const props = defineProps({ account: Number, currency: Number, sale: Boolean })
const balance = ref()
watch(() => [props.account, props.currency], async ([account, currency], _, cleanup) => {
  balance.value = null
  if (!account || !currency) return
  const controller = new AbortController()
  cleanup(() => controller.abort())
  try {
    const response = await fetch((props.sale ? '/api/sales' : '/api/purchases') + '/balance?' + new URLSearchParams({ account, currency }), { signal: controller.signal })
    if (!response.ok) throw new Error()
    balance.value = (await response.json()).balance
  } catch { if (!controller.signal.aborted) balance.value = undefined }
}, { immediate: true })
</script>

<template>
  <UBadge v-if="balance != null" variant="soft" color="neutral" class="whitespace-normal"
    :label="t('balance') + ' · ' + money(balance) + ' (' + amountWords(balance, language) + ')'" />
  <UBadge v-else-if="balance === undefined" variant="soft" color="error" :label="t('error')" />
</template>
