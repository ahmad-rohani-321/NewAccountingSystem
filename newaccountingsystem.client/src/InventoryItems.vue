<script setup>
import { computed, ref, watch } from 'vue'
import { useToast } from '#imports'
import { language } from './preferences'
import { rtl, t } from './locale'
import ItemEditor from './ItemEditor.vue'

const props = defineProps({ panel: Object, token: String })
const emit = defineEmits(['reload'])
const toast = useToast()
const list = ref({ items: [] })
const editor = ref()
const status = ref()
const preview = ref()
const busy = ref(false)
const failed = ref(false)
const query = ref('')
const page = ref(1)
const sort = ref('id')
const descending = ref(false)
const editable = computed(() => props.panel.canManageInventory)
const pinning = computed(() => ({
  left: editable.value && rtl.value ? ['actions'] : [],
  right: editable.value && !rtl.value ? ['actions'] : [],
}))
const keys = ['id', 'name', 'alias', 'sku', 'serial', 'description', 'isActive', 'minimumQuantity', 'category', 'unit']
const columns = computed(() => [
  { id: 'photo', header: t('photo') },
  ...keys.map(accessorKey => ({ accessorKey, header: t(accessorKey) })),
  ...(editable.value ? [{ id: 'actions', header: t('action') }] : []),
])
const filtered = computed(() => {
  const term = query.value.trim().toLowerCase()
  const collator = new Intl.Collator(language.value, { numeric: true, sensitivity: 'base' })
  return list.value.items.filter(item => keys.some(key => String(display(item, key)).toLowerCase().includes(term)))
    .sort((a, b) => {
      const k = sort.value
      const result = k === 'minimumQuantity' ? Number(a[k]) - Number(b[k]) : collator.compare(a[k], b[k])
      return (descending.value ? -result : result) || a.id - b.id
    })
})
const visible = computed(() => filtered.value.slice((page.value - 1) * 15, page.value * 15))
watch(query, () => { page.value = 1 })
function display(item, key) {
  return key === 'isActive' ? t(item.isActive ? 'active' : 'inactive') : item[key] || '—'
}
function order(key) {
  descending.value = sort.value === key && !descending.value
  sort.value = key
  page.value = 1
}
function actions(item) {
  return [
    { label: t('editItem'), icon: 'i-lucide-pencil', onSelect: () => { editor.value = { mode: 'editItem', item } } },
    { label: t(item.isActive ? 'deactivate' : 'activate'), icon: 'i-lucide-power', onSelect: () => { status.value = item } },
    { label: t('openingStock'), icon: 'i-lucide-package-plus', onSelect: () => {
      if (item.hasStock) toast.add({ title: t('alreadyStocked'), color: 'warning' })
      else editor.value = { mode: 'openingStock', item }
    } },
  ]
}
let ticket = 0
async function load() {
  const current = ++ticket
  busy.value = true
  failed.value = false
  try {
    const r = await fetch('/api/items')
    if ([401, 403].includes(r.status)) return emit('reload')
    if (!r.ok) throw new Error()
    const data = await r.json()
    if (ticket === current) {
      list.value = data
      page.value = Math.min(page.value, Math.ceil(filtered.value.length / 15) || 1)
    }
  } catch { failed.value = true }
  finally { if (ticket === current) busy.value = false }
}
watch(() => props.panel, () => load(), { immediate: true })
function saved() {
  if (editor.value && !editor.value.item) {
    query.value = ''
    page.value = 1
    sort.value = 'id'
    descending.value = true
  }
  // Do not expose stale actions while reloading a just-edited item.
  list.value = { ...list.value, items: [] }
  editor.value = null
  status.value = null
  toast.add({ title: t('saved'), color: 'success' })
  load()
}
async function toggle() {
  busy.value = true
  try {
    const r = await fetch('/api/items/' + status.value.id + '/active', {
      method: 'PUT', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': props.token },
      body: JSON.stringify(!status.value.isActive),
    })
    if ([401, 403].includes(r.status)) return emit('reload')
    if (!r.ok) throw new Error()
    saved()
  } catch {
    busy.value = false
    toast.add({ title: t('error'), color: 'error' })
  }
}
</script>

<template>
  <ItemEditor v-if="editor && editable" v-bind="editor" :next-number="list.nextNumber" :token="token"
    @cancel="editor = null" @reload="emit('reload')" @saved="saved" />
  <UAlert v-else-if="failed" color="error" :title="t('error')" :actions="[{ label: t('retry'), onClick: load }]" />
  <UCard v-else class="min-w-0 overflow-hidden bg-elevated" :ui="{
    header: 'flex items-center flex-wrap gap-3', body: 'p-0 sm:p-0',
    footer: 'flex flex-wrap items-center justify-between gap-3',
  }">
    <template #header>
      <UInput v-model="query" dir="auto" :placeholder="t('search')" :aria-label="t('search')" class="grow basis-52" icon="i-lucide-search" />
      <template v-if="editable">
        <UButton icon="i-lucide-download" color="neutral" variant="outline" :label="t('itemTemplate')"
          :href="'/api/items/template?language=' + language" external download="Items.xlsx" />
        <UButton icon="i-lucide-list-plus" variant="soft" :label="t('bulkItems')" :disabled="busy" @click="editor = { mode: 'bulkItems' }" />
        <UButton icon="i-lucide-plus" :label="t('createItem')" :disabled="busy" @click="editor = { mode: 'createItem' }" />
      </template>
      <UFieldGroup class="w-full md:hidden">
        <USelect :model-value="sort" :items="keys.map(value => ({ value, label: t(value) }))" :aria-label="t('sortBy')"
          class="grow" @update:model-value="order" />
        <UButton color="neutral" variant="outline" :label="t(descending ? 'descending' : 'ascending')" @click="order(sort)" />
      </UFieldGroup>
    </template>
    <UPageList v-if="visible.length" divide class="md:hidden">
      <UPageCard v-for="item in visible" :key="item.id" variant="naked" class="p-4 break-words" :title="item.name"
        :description="item.description" :ui="{ footer: 'flex gap-2 flex-wrap' }">
        <template #leading>
          <UButton v-if="item.photo" variant="ghost" :avatar="{ src: item.photo, size: 'xl' }" :aria-label="t('photo')" @click="preview = item" />
        </template>
        <template #footer>
          <UBadge v-for="key in keys.filter(k => !['name','description'].includes(k))" :key="key" color="neutral"
            variant="subtle" class="whitespace-normal" :label="t(key) + ' · ' + display(item, key)" />
          <UDropdownMenu v-if="editable" :items="actions(item)">
            <UButton :label="t('action')" variant="soft" trailing-icon="i-lucide-chevron-down" />
          </UDropdownMenu>
        </template>
      </UPageCard>
    </UPageList>
    <UTable :data="visible" :columns="columns" :loading="busy" :class="visible.length ? 'hidden md:block' : ''"
      :column-pinning="pinning"
      :empty="t('empty')" :ui="{ th: 'text-start bg-muted', td: 'text-start max-w-56 break-words whitespace-normal' }">
      <template v-for="key in keys" :key="key" #[`${key}-header`]>
        <UButton variant="ghost" :color="sort === key ? 'primary' : 'neutral'" :label="t(key)" class="-ms-2"
          :trailing-icon="sort !== key ? 'i-lucide-arrow-up-down' : descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'"
          @click="order(key)" />
      </template>
      <template #photo-cell="{ row }">
        <UButton v-if="row.original.photo" variant="ghost" :avatar="{ src: row.original.photo, size: 'xl' }"
          :aria-label="t('photo')" @click="preview = row.original" />
        <UAvatar v-else icon="i-lucide-package" class="rounded-lg" />
      </template>
      <template #isActive-cell="{ row }">
        <UBadge variant="subtle" :color="row.original.isActive ? 'success' : 'neutral'" :label="display(row.original, 'isActive')" />
      </template>
      <template #actions-cell="{ row }">
        <UDropdownMenu :items="actions(row.original)">
          <UButton icon="i-lucide-ellipsis" color="neutral" variant="ghost" :aria-label="t('action') + ' ' + row.original.name" />
        </UDropdownMenu>
      </template>
    </UTable>
    <template #footer>
      <UBadge color="neutral" variant="soft" :label="t('records') + ' · ' + filtered.length" />
      <UPagination v-if="filtered.length > 15" v-model:page="page" :total="filtered.length" :items-per-page="15" :sibling-count="0" />
    </template>
  </UCard>
  <UModal v-if="status && editable" :open="true" :title="status.name" :description="t('inventoryConfirm')"
    :dismissible="!busy" :close="!busy" @update:open="!$event && (status = null)">
    <template #footer>
      <UButton :label="t(status.isActive ? 'deactivate' : 'activate')" :color="status.isActive ? 'error' : 'primary'" :loading="busy" @click="toggle" />
      <UButton :label="t('cancel')" color="neutral" variant="ghost" :disabled="busy" @click="status = null" />
    </template>
  </UModal>
  <UModal v-if="preview" :open="true" :title="preview.name" @update:open="!$event && (preview = null)">
    <template #body><UAvatar :src="preview.photo" class="h-[60dvh] w-full rounded-lg" :ui="{ image: 'object-contain' }" /></template>
  </UModal>
</template>
