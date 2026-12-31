<script setup>
import { displayColumn, digits } from './numberFormat'
import { computed, onUnmounted, ref, watch } from 'vue'
import { useToast } from '#imports'
import { t } from './locale'
import InventoryEditor from './InventoryEditor.vue'

const props = defineProps({ section: String, token: String, panel: Object })
const emit = defineEmits(['reload'])
const toast = useToast()
const icons = { warehouses: 'warehouse', categories: 'tags', units: 'ruler' }
const keys = ['id', 'name', 'description', 'isActive']
const columns = computed(() => [
  ...keys.map(accessorKey => displayColumn(accessorKey, t(accessorKey))),
  ...(props.panel.canManageInventory ? [{ id: 'actions', header: t('action') }] : []),
])
const rows = ref([])
const total = ref(0)
const page = ref(1)
const search = ref('')
const sort = ref('id')
const descending = ref(false)
const loading = ref(false)
const failed = ref(false)
const editor = ref()
let timer
let version = 0
async function load(next = page.value) {
  clearTimeout(timer)
  const ticket = ++version
  page.value = next
  loading.value = true
  failed.value = false
  try {
    const query = new URLSearchParams({ page: next, search: search.value, sort: sort.value, descending: descending.value })
    const response = await fetch('/api/panel/records/' + props.section + '?' + query)
    if (ticket !== version) return
    if (response.status === 401 || response.status === 403) return emit('reload')
    if (!response.ok) throw new Error()
    const data = await response.json()
    if (ticket !== version) return
    if (!data.rows.length && next > 1) return load(1)
    rows.value = data.rows
    total.value = data.total
  } catch {
    if (ticket === version) failed.value = true
  } finally {
    if (ticket === version) loading.value = false
  }
}
watch(() => props.panel, () => load(), { immediate: true })
watch(search, () => {
  clearTimeout(timer)
  timer = setTimeout(() => load(1), 250)
})
onUnmounted(() => { clearTimeout(timer); version++ })
function order(key) {
  descending.value = key === sort.value && !descending.value
  sort.value = key
  load(1)
}
function actions(row) {
  return ['inventoryEdit', row.isActive ? 'deactivate' : 'activate'].map(action => ({
    label: t(action),
    icon: action === 'inventoryEdit' ? 'i-lucide-pencil' : 'i-lucide-power',
    onSelect: () => { editor.value = { action, row } },
  }))
}
function saved() {
  const created = !editor.value.row
  editor.value = null
  toast.add({ title: t('saved'), color: 'success' })
  if (created) {
    sort.value = 'id'
    descending.value = true
    page.value = 1
    if (search.value) {
      search.value = ''
      return
    }
  }
  load()
}
</script>

<template>
  <UCard :id="section" class="min-w-0 bg-elevated" :ui="{
    header: 'flex flex-wrap gap-3 items-center', body: 'p-0 sm:p-0', footer: 'flex justify-end',
  }">
    <template #header>
      <UBadge variant="soft" size="lg" :icon="'i-lucide-' + icons[section]" :label="t(section) + ' · ' + digits(total)" />
      <UInput v-model="search" class="w-full sm:w-52 sm:ms-auto" icon="i-lucide-search" dir="auto"
        :aria-label="t('search') + ' ' + t(section)" :placeholder="t('search')" maxlength="120" />
      <UButton v-if="panel.canManageInventory" icon="i-lucide-plus" :label="t('add_' + section)"
        @click="editor = { action: 'inventoryCreate' }" />
      <UFieldGroup class="w-full md:hidden">
        <USelect :model-value="sort" :items="keys.map(value => ({ value, label: t(value) }))"
          class="grow" :aria-label="t('sortBy')" @update:model-value="order" />
        <UButton color="neutral" variant="outline" :icon="descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'"
          :label="t(descending ? 'descending' : 'ascending')" @click="order(sort)" />
      </UFieldGroup>
    </template>
    <UAlert v-if="failed" color="error" :title="t('error')" :actions="[{ label: t('retry'), onClick: () => load() }]" />
    <template v-else>
      <UPageList v-if="rows.length" divide class="md:hidden">
        <UPageCard v-for="row in rows" :key="row.id" variant="naked" class="p-4 break-words"
          :title="row.name" :description="row.description" :ui="{ footer: 'flex gap-2 items-center flex-wrap' }">
          <template #footer>
            <UBadge color="neutral" variant="soft" :label="'#' + digits(row.id)" />
            <UBadge :color="row.isActive ? 'success' : 'neutral'" variant="subtle" :label="t(row.isActive ? 'active' : 'inactive')" />
            <UDropdownMenu v-if="panel.canManageInventory" :items="actions(row)">
              <UButton class="ms-auto" variant="soft" size="sm" :label="t('action')" trailing-icon="i-lucide-chevron-down" />
            </UDropdownMenu>
          </template>
        </UPageCard>
      </UPageList>
      <UTable :class="rows.length ? 'hidden md:block' : ''" :columns="columns" :data="rows" :loading="loading"
        :empty="t('empty')" :ui="{ th: 'text-start bg-muted', td: 'text-start whitespace-normal max-w-72 break-words' }">
        <template v-for="key in keys" :key="key" #[`${key}-header`]>
          <UButton variant="ghost" :color="sort === key ? 'primary' : 'neutral'" class="-ms-2" :label="t(key)"
            :trailing-icon="sort !== key ? 'i-lucide-arrow-up-down' : descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'"
            @click="order(key)" />
        </template>
        <template #isActive-cell="{ row }">
          <UBadge :color="row.original.isActive ? 'success' : 'neutral'" variant="subtle" :label="t(row.original.isActive ? 'active' : 'inactive')" />
        </template>
        <template #actions-cell="{ row }">
          <UDropdownMenu :items="actions(row.original)">
            <UButton icon="i-lucide-ellipsis" color="neutral" variant="ghost" :aria-label="t('action') + ' ' + row.original.name" />
          </UDropdownMenu>
        </template>
      </UTable>
    </template>
    <template v-if="total > 15" #footer>
      <UPagination :page="page" :total="total" :items-per-page="15" :sibling-count="0" :show-edges="false" size="sm" @update:page="load" />
    </template>
  </UCard>
  <InventoryEditor v-if="editor && panel.canManageInventory" :section="section" :token="token" v-bind="editor"
    @close="editor = null" @saved="saved" @reload="emit('reload')" />
</template>
