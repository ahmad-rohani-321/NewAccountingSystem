<script setup>
import { displayColumn, money, quantity, digits } from './numberFormat'
import { computed, ref, watch } from 'vue'
import { useToast } from '#imports'
import { language } from './preferences'
import { t } from './locale'
import StockMovement from './StockMovement.vue'

const props = defineProps({ panel: Object, token: String, alerts: Boolean })
const emit = defineEmits(['reload'])
const toast = useToast()
const rows = ref([])
const editor = ref()
const loading = ref(false)
const failed = ref(false)
const search = ref('')
const sort = ref('')
const descending = ref(false)
const keys = props.alerts
  ? ['id', 'item', 'unit', 'warehouse', 'minimumQuantity', 'quantity']
  : ['item', 'unit', 'warehouse', 'quantity', 'stockPrice']
const columns = computed(() => [
  ...keys.map(accessorKey => displayColumn(accessorKey, t(accessorKey))),
  ...(props.alerts ? [] : [{ id: 'actions', header: t('action') }]),
])
const results = computed(() => {
  const terms = search.value.trim().toLowerCase().split(/\s+/)
  const output = rows.value.filter(row => {
    const text = keys.map(k => row[k]).join(' ').toLowerCase()
    return terms.every(term => text.includes(term))
  })
  const key = sort.value
  if (key) {
    const collator = new Intl.Collator(language.value, { sensitivity: 'base', numeric: true })
    output.sort((a, b) => {
      const difference = ['quantity', 'minimumQuantity', 'stockPrice'].includes(key)
        ? Number(a[key]) - Number(b[key]) : collator.compare(a[key], b[key])
      return descending.value ? -difference : difference
    })
  }
  return output
})
function order(key) {
  descending.value = sort.value === key && !descending.value
  sort.value = key
}
const actions = [
  { mode: 'withdrawStock', icon: 'i-lucide-package-minus' },
  { mode: 'transferStock', icon: 'i-lucide-arrow-left-right' },
]
let version = 0
async function load() {
  const current = ++version
  loading.value = true
  failed.value = false
  try {
    const response = await fetch('/api/stock-items' + (props.alerts ? '/minimum' : ''), { cache: 'no-store' })
    if ([401, 403].includes(response.status)) return emit('reload')
    if (!response.ok) throw new Error()
    const data = await response.json()
    if (current === version) rows.value = data
  } catch {
    if (current === version) failed.value = true
  } finally {
    if (current === version) loading.value = false
  }
}
watch(() => props.panel, load, { immediate: true })
function saved() {
  editor.value = null
  toast.add({ title: t('saved'), color: 'success' })
  load()
}
</script>

<template>
  <StockMovement v-if="editor" v-bind="editor" :token="token" @cancel="editor = null" @saved="saved" @reload="emit('reload')" />
  <UAlert v-else-if="failed" color="error" :title="t('error')" :actions="[{ label: t('retry'), onClick: load }]" />
  <template v-else>
    <UAlert v-if="alerts" icon="i-lucide-triangle-alert" :color="rows.length ? 'warning' : 'neutral'"
      variant="soft" :title="t('minAlertsHint')" />
    <UCard class="min-w-0 overflow-hidden bg-elevated" :ui="{
      header: 'flex flex-wrap items-center gap-3 print:hidden', body: 'p-0 sm:p-0',
    }">
      <template #header>
        <UInput v-model="search" icon="i-lucide-search" :placeholder="t('search')" :aria-label="t('search')"
          dir="auto" class="w-full sm:w-72" />
        <UBadge color="neutral" variant="subtle" :label="t('records') + ' · ' + digits(results.length)" />
        <UButton v-if="!alerts" icon="i-lucide-plus" :label="t('newStock')" class="ms-auto"
          :disabled="loading" @click="editor = { mode: 'newStock' }" />
        <UFieldGroup class="w-full md:hidden">
          <USelect :model-value="sort || undefined" :items="keys.map(value => ({ value, label: t(value) }))"
            :placeholder="t('sortBy')" :aria-label="t('sortBy')" class="grow min-w-0" @update:model-value="order" />
          <UButton color="neutral" variant="outline" :disabled="!sort" :label="t(descending ? 'descending' : 'ascending')" @click="order(sort)" />
        </UFieldGroup>
      </template>
      <UPageList v-if="results.length" divide class="md:hidden print:hidden">
        <UPageCard v-for="row in results" :key="row.id" :title="row.item" :description="row.warehouse"
          variant="naked" class="p-4 break-words" :ui="{ footer: 'flex flex-wrap items-center gap-2' }">
          <template #footer>
            <UBadge v-if="alerts" color="neutral" variant="soft" :label="'#' + digits(row.id)" />
            <UBadge :color="alerts ? 'warning' : 'primary'" variant="subtle" :label="quantity(row.quantity) + ' ' + row.unit" />
            <UBadge color="neutral" variant="soft"
              :label="alerts ? t('minimumQuantity') + ' · ' + quantity(row.minimumQuantity) : t('stockPrice') + ' · ' + money(row.stockPrice)" />
            <template v-if="!alerts">
              <UButton v-for="a in actions" :key="a.mode" size="sm" variant="soft" :icon="a.icon" :label="t(a.mode)"
                :disabled="loading" @click="editor = { mode: a.mode, source: row }" />
            </template>
          </template>
        </UPageCard>
      </UPageList>
      <UTable :data="results" :columns="columns" :loading="loading" :empty="t('empty')"
        :class="results.length ? 'hidden md:block print:block' : ''"
        :ui="{ th: 'text-start bg-muted', td: 'text-start max-w-64 whitespace-normal break-words' }">
        <template v-for="key in keys" :key="key" #[`${key}-header`]>
          <UButton variant="ghost" :color="sort === key ? 'primary' : 'neutral'" :label="t(key)" class="-ms-2"
            :trailing-icon="sort !== key ? 'i-lucide-arrow-up-down' : descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'"
            @click="order(key)" />
        </template>
        <template #quantity-cell="{ row }">
          <UBadge variant="subtle" :color="alerts ? 'warning' : 'primary'" class="tabular-nums" :label="quantity(row.original.quantity)" />
        </template>
        <template #actions-cell="{ row }">
          <UFieldGroup class="print:hidden">
            <UButton v-for="a in actions" :key="a.mode" size="sm" :color="a.mode === 'transferStock' ? 'primary' : 'neutral'"
              variant="soft" :icon="a.icon" :label="t(a.mode)" :disabled="loading"
              @click="editor = { mode: a.mode, source: row.original }" />
          </UFieldGroup>
        </template>
      </UTable>
    </UCard>
  </template>
</template>
