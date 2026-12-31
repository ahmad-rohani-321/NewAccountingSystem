<script setup>

import { useNumericField, money, digits } from './numberFormat'
import { computed, ref, watch } from 'vue'
import { useToast } from '#imports'
import { t } from './locale'
import { decimal, validAmount } from './accountAmounts'

const numericField = useNumericField()
const props = defineProps({ panel: Object, token: String })
const emit = defineEmits(['reload'])
const toast = useToast()
const rows = ref([])
const search = ref('')
const edit = ref()
const busy = ref(false)
const error = ref('')
const visible = computed(() => rows.value.filter(row =>
  [row.name, row.sku, row.unit].join(' ').toLowerCase().includes(search.value.trim().toLowerCase())))
const columns = computed(() => ['item', 'unit', 'salePrice', 'inventoryEdit'].map(id => ({ id, header: t(id) })))
function openEditor(row) {
  edit.value = { ...row }
  error.value = ''
}

async function request(save = false) {
  if (busy.value) return
  error.value = ''
  busy.value = true
  try {
    if (save) {
      const { id, price } = edit.value
      if (!String(price).trim() || !validAmount(price) || Number(decimal(price)) < 0) {
        error.value = 'priceInvalid'
        return
      }
      const response = await fetch('/api/item-prices/' + id, {
        method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': props.token },
        body: JSON.stringify({ price: decimal(price) }),
      })
      if (!response.ok) {
        if ([401, 403].includes(response.status)) return emit('reload')
        error.value = (await response.json()).error || 'priceInvalid'
        return
      }
      toast.add({ title: t('saved'), color: 'success' })
    }
    edit.value = null
    const response = await fetch('/api/item-prices')
    if ([401, 403].includes(response.status)) return emit('reload')
    if (!response.ok) throw new Error()
    rows.value = await response.json()
  } catch { error.value = 'error' }
  finally { busy.value = false }
}
watch(() => props.panel, () => request(), { immediate: true })
</script>

<template>
  <UCard class="min-w-0 overflow-hidden bg-elevated" :ui="{ body: 'p-0 sm:p-0', header: 'flex flex-wrap items-center justify-between gap-3' }">
    <template #header>
      <UBadge variant="subtle" :label="t('records') + ' · ' + digits(visible.length)" />
      <UInput v-model="search" dir="auto" icon="i-lucide-search" :placeholder="t('search')" :aria-label="t('search')" />
    </template>
    <UAlert v-if="error && !edit" color="error" :title="t(error)" :actions="[{ label: t('retry'), onClick: () => request() }]" />
    <UPageList v-if="visible.length" divide class="md:hidden">
      <UPageCard v-for="row in visible" :key="row.id" variant="naked" class="p-4 break-words"
        :title="row.name" :description="[row.sku, row.unit].filter(Boolean).join(' · ')"
        :ui="{ footer: 'flex items-center justify-between gap-2' }">
        <template #leading><UAvatar :src="row.photo || undefined" icon="i-lucide-package" /></template>
        <template #footer>
          <UBadge variant="soft" :label="t('salePrice') + ' · ' + money(row.price)" />
          <UButton icon="i-lucide-pencil" color="neutral" variant="outline" :label="t('inventoryEdit')" @click="openEditor(row)" />
        </template>
      </UPageCard>
    </UPageList>
    <UTable :class="visible.length ? 'hidden md:block' : ''" :columns="columns" :data="visible" :empty="t('empty')" :loading="busy">
      <template #item-cell="{ row }">
        <UUser :name="row.original.name" :description="row.original.sku" :avatar="{ src: row.original.photo || undefined, icon: 'i-lucide-package' }" />
      </template>
      <template #unit-cell="{ row }">{{ row.original.unit }}</template>
      <template #salePrice-cell="{ row }"><UBadge dir="ltr" variant="soft" :label="money(row.original.price)" /></template>
      <template #inventoryEdit-cell="{ row }">
        <UButton icon="i-lucide-pencil" color="neutral" variant="outline" :label="t('inventoryEdit')" @click="openEditor(row.original)" />
      </template>
    </UTable>
  </UCard>
  <UModal :open="!!edit" :dismissible="!busy" :title="t('salePrice')" :description="edit?.name" @update:open="open => !open && request()">
    <template #body>
      <UForm v-if="edit" :state="edit" :disabled="busy" class="space-y-4" @submit="request(true)">
        <UFormField name="price" :label="t('salePrice')" required :help="edit.unit" :error="error ? t(error) : undefined">
          <UInput v-bind="numericField(edit, 'price')" class="w-full" autofocus />
        </UFormField>
        <UFieldGroup>
          <UButton type="submit" :label="t('save')" :loading="busy" />
          <UButton color="neutral" variant="outline" :label="t('cancel')" @click="request()" />
        </UFieldGroup>
      </UForm>
    </template>
  </UModal>
</template>
