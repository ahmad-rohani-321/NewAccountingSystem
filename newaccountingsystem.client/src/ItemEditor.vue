<script setup>

import { useNumericField, digits } from './numberFormat'
import { computed, nextTick, onMounted, ref } from 'vue'
import { t } from './locale'
import { language } from './preferences'
import { decimal, validAmount } from './accountAmounts'

const numericField = useNumericField()
const props = defineProps({ mode: String, item: Object, nextNumber: Number, token: String })
const emit = defineEmits(['cancel', 'reload', 'saved'])
const stock = props.mode === 'openingStock'
const bulk = props.mode === 'bulkItems'
const options = ref()
const rows = ref([])
const busy = ref(false)
const error = ref('')
const page = ref(1)
const size = 5
const visible = computed(() => rows.value.slice((page.value - 1) * size, page.value * size))
let counter = props.nextNumber
let key = 0
const imageHint = bulk ? 'bulkImage' : 'itemImage'
const stockUnits = computed(() => options.value.conversions.filter(c => Number(c.main) > 0))
const missing = computed(() => stock ? !options.value.warehouses.length || !stockUnits.value.length
  : !options.value.categories.length || !options.value.units.length)
function newConversion() {
  return { unitId: undefined, main: '1', sub: '', remarks: '' }
}
function availableUnits(row, current) {
  return options.value.units.filter(u => u.id !== row.unitId &&
    !row.conversions.some(c => c !== current && c.unitId === u.id))
}
function unitName(id) {
  return options.value.units.find(u => u.id === id)?.name
}
function product(data = {}) {
  return { name: '', alias: '', description: '', serial: '', minimumQuantity: '0', conversions: [], ...data, key: ++key }
}
function add() {
  if (stock) rows.value.push({ key: ++key, quantity: '', price: '', remarks: '' })
  else {
    let sku
    do { sku = 'ITM' + String(counter++).padStart(3, '0') }
    while (rows.value.some(r => r.sku.trim().toUpperCase() === sku))
    rows.value.push(product({ sku }))
  }
  page.value = Math.ceil(rows.value.length / size)
}
function remove(row) {
  rows.value.splice(rows.value.indexOf(row), 1)
  page.value = Math.min(page.value, Math.ceil(rows.value.length / size))
}
function reset() {
  rows.value = []
  counter = props.nextNumber
  error.value = ''
  add()
}
function selectMain(row, id) {
  if (row.unitId && row.unitId !== id) row.conversions = []
  row.unitId = id
  row.error = ''
}
async function request(path, body, method = 'POST') {
  const headers = { 'X-CSRF-TOKEN': props.token }
  if (body && !(body instanceof FormData)) {
    headers['Content-Type'] = 'application/json'
    body = JSON.stringify(body)
  }
  const response = await fetch('/api/items' + path, { method: body ? method : 'GET', headers, body })
  if (response.status === 401) emit('reload')
  const data = await response.json().catch(() => null)
  if (!response.ok) throw { error: data?.error || (response.status === 403 ? 'denied' : 'invalid'), row: data?.row }
  return data
}
async function load() {
  error.value = ''
  try {
    options.value = await request('/options' + (props.item ? '?id=' + props.item.id : ''))
    if (stock || bulk) add()
    else {
      const row = product(props.item || { sku: 'ITM' + String(counter).padStart(3, '0') })
      row.conversions = options.value.conversions.filter(c => c.unitId !== row.unitId)
      if (!options.value.categories.some(x => x.id === row.categoryId)) row.categoryId = undefined
      selectMain(row, options.value.units.find(x => x.id === row.unitId)?.id)
      rows.value = [row]
    }
  } catch (e) { error.value = e.error || 'error' }
}
function match(list, value) {
  const text = value.trim()
  const found = list.filter(x => x.name.trim().toUpperCase() === text.toUpperCase())
  if (found.length === 1) return found[0].id
  return list.find(x => String(x.id) === text || x.name.trim() + ' (' + x.id + ')' === text)?.id
}
async function importSheet(file) {
  if (!file || busy.value) return
  if (!file.name.toLowerCase().endsWith('.xlsx') || file.size > 5242880) {
    error.value = 'invalidWorkbook'
    return
  }
  busy.value = true
  error.value = ''
  try {
    const form = new FormData()
    form.set('file', file)
    const data = await request('/workbook', form)
    rows.value = data.map(cells => {
      const [name, alias, sku, serial, description, minimum, category, unit] = cells
      const conversions = []
      for (let i = 8; i < cells.length; i += 4) {
        const values = cells.slice(i, i + 4)
        if (values.some(Boolean)) conversions.push({ unitId: match(options.value.units, values[0]),
          main: values[1], sub: values[2], remarks: values[3], original: values[0] })
      }
      return product({ name, alias, sku, serial, description, minimumQuantity: minimum || '0', conversions,
        categoryId: match(options.value.categories, category), unitId: match(options.value.units, unit),
        originalCategory: category, originalUnit: unit })
    })
    page.value = 1
  } catch (e) { error.value = e.error || 'invalidWorkbook' }
  finally { busy.value = false }
}
function validate(row) {
  if (stock) {
    if (!row.conversionId || !row.warehouseId || !validAmount(row.quantity) ||
      Number(decimal(row.quantity)) <= 0 || !validAmount(row.price)) return 'stockRequired'
    return ''
  }
  if (!row.name.trim() || !row.sku.trim() || !row.unitId || !row.categoryId ||
    !validAmount(row.minimumQuantity) || Number(decimal(row.minimumQuantity)) < 0) return 'itemRequired'
  if (row.file && (!/\.(png|jpe?g)$/i.test(row.file.name) || row.file.size > (bulk ? 5242880 : 500000))) return imageHint
  const used = new Set([row.unitId])
  for (const c of row.conversions) {
    const a = Number(decimal(c.main))
    const b = Number(decimal(c.sub))
    if (!c.unitId || used.has(c.unitId) || !validAmount(c.main) || !validAmount(c.sub) ||
      a <= 0 || b <= 0) return 'invalidConversion'
    used.add(c.unitId)
  }
  return ''
}
function payload(row) {
  const { name, alias, sku, serial, description, categoryId, unitId } = row
  return { name, alias, sku, serial, description, categoryId, unitId, minimumQuantity: decimal(row.minimumQuantity),
    conversions: row.conversions.map(c => ({ unitId: c.unitId, main: decimal(c.main), sub: decimal(c.sub), remarks: c.remarks })) }
}
async function save() {
  if (busy.value || missing.value) return
  busy.value = true
  error.value = ''
  try {
    rows.value.forEach(r => { r.error = validate(r) })
    const invalid = rows.value.findIndex(r => r.error)
    if (invalid >= 0) throw { row: invalid + 1, error: rows.value[invalid].error }
    if (stock) {
      await request('/' + props.item.id + '/opening', rows.value.map(r => ({
        conversionId: r.conversionId, warehouseId: r.warehouseId, quantity: decimal(r.quantity),
        price: decimal(r.price), remarks: r.remarks,
      })))
    } else {
      const form = new FormData()
      form.set('bulk', String(bulk))
      form.set('items', JSON.stringify(rows.value.map(payload)))
      rows.value.forEach((r, i) => { if (r.file) form.set(String(i), r.file) })
      await request(props.item ? '/' + props.item.id : '', form, props.item ? 'PUT' : 'POST')
    }
    emit('saved')
  } catch (e) {
    const row = rows.value[e.row - 1]
    if (row) {
      row.error = e.error
      page.value = Math.ceil(e.row / size)
    } else error.value = e.error || 'error'
    await nextTick()
    document.querySelector('[data-item-error]')?.scrollIntoView({ block: 'center' })
  } finally { busy.value = false }
}
onMounted(load)
</script>

<template>
  <UPageCard variant="naked" :title="t(mode)" :description="item?.name || (bulk ? t('itemLimit') : undefined)" />
  <UAlert v-if="error" data-item-error color="error" :title="t(error)" :actions="!options ? [{ label: t('retry'), onClick: load }] : []" />
  <UProgress v-if="!options && !error" />
  <UForm v-if="options" :state="rows" :disabled="busy" class="space-y-5" @submit="save">
    <UAlert v-if="missing" color="warning" :title="t(stock ? 'stockSetup' : 'itemSetup')" />
    <UCard v-if="bulk" class="bg-elevated" :ui="{ body: 'flex flex-wrap gap-3 items-center' }">
      <UButton type="button" icon="i-lucide-download" color="neutral" variant="outline" :label="t('itemTemplate')"
        :href="'/api/items/template?language=' + language" external download="Items.xlsx" />
      <UFileUpload accept=".xlsx" class="w-auto" :reset="true" @update:model-value="importSheet">
        <template #default="{ open }">
          <UButton type="button" icon="i-lucide-file-spreadsheet" :label="t('importSheet')" :loading="busy" @click="open()" />
        </template>
      </UFileUpload>
      <UButton type="button" color="neutral" variant="ghost" icon="i-lucide-rotate-ccw" :label="t('resetItems')" @click="reset" />
    </UCard>
    <UCard v-for="(row, i) in visible" :key="row.key" class="bg-elevated"
      :ui="{ body: 'space-y-5', header: 'flex justify-between items-center gap-2' }">
      <template v-if="bulk || stock" #header>
        <UBadge :label="t('bulkRow') + ' ' + digits((page - 1) * size + i + 1)" variant="subtle" />
        <UButton type="button" variant="ghost" color="error" icon="i-lucide-trash-2" :label="t('removeRow')"
          :disabled="busy || rows.length === 1" @click="remove(row)" />
      </template>
      <UAlert v-if="row.error" data-item-error :title="t(row.error)" variant="soft" color="error" />
      <UPageGrid v-if="stock" class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
        <UFormField :label="t('stockUnit')" required>
          <USelect v-model="row.conversionId" :items="stockUnits" value-key="id" label-key="name" :placeholder="t('stockUnit')" class="w-full" />
        </UFormField>
        <UFormField :label="t('quantity')" required>
          <UInput v-bind="numericField(row, 'quantity', 'inventory')" name="quantity" class="w-full" />
        </UFormField>
        <UFormField :label="t('warehouse')" required>
          <USelectMenu v-model="row.warehouseId" :items="options.warehouses" value-key="id" label-key="name" :placeholder="t('warehouse')" class="w-full" />
        </UFormField>
        <UFormField :label="t('purchaseBasePrice')">
          <UInput v-bind="numericField(row, 'price')" name="price" class="w-full" />
        </UFormField>
        <UFormField :label="t('remarks')" class="lg:col-span-2">
          <UInput v-model="row.remarks" dir="auto" class="w-full" />
        </UFormField>
      </UPageGrid>
      <template v-else>
        <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
          <UFormField v-for="field in ['name', 'alias', 'sku', 'serial']" :key="field" :label="t(field)" :required="['name','sku'].includes(field)">
            <UInput v-model="row[field]" :name="field" dir="auto" class="w-full" autocomplete="off" />
          </UFormField>
          <UFormField :label="t('category')" required>
            <USelectMenu v-model="row.categoryId" :items="options.categories" value-key="id" label-key="name"
              :placeholder="row.originalCategory || t('category')" class="w-full" />
          </UFormField>
          <UFormField :label="t('unit')" required :help="row.conversions.length ? t('changeMainHint') : undefined">
            <USelectMenu :model-value="row.unitId" :items="options.units" value-key="id" label-key="name"
              :placeholder="row.originalUnit || t('unit')" class="w-full" @update:model-value="selectMain(row, $event)" />
          </UFormField>
          <UFormField :label="t('minimumQuantity')">
            <UInput v-bind="numericField(row, 'minimumQuantity', 'inventory')" name="minimumQuantity" class="w-full" />
          </UFormField>
          <UFormField :label="t('description')">
            <UTextarea v-model="row.description" dir="auto" :rows="3" class="w-full" />
          </UFormField>
          <UFormField :label="t('photo')">
            <UAvatar v-if="row.photo && !row.file" :src="row.photo" class="size-16 rounded-lg" />
            <UFileUpload v-model="row.file" accept=".jpg,.jpeg,.png" :label="t(imageHint)" class="min-h-24" />
          </UFormField>
        </UPageGrid>
        <USeparator v-if="row.conversions.length" :label="t('conversions')" />
        <UPageGrid v-for="(c, j) in row.conversions" :key="j" class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3 items-end">
          <UFormField :label="t('subUnit')">
            <USelect v-model="c.unitId" :items="availableUnits(row, c)" value-key="id" label-key="name"
              :placeholder="c.original || t('subUnit')" class="w-full" />
          </UFormField>
          <UFormField v-for="k in ['main','sub']" :key="k" :label="t(k === 'main' ? 'mainQty' : 'subQty')"
            :hint="unitName(k === 'main' ? row.unitId : c.unitId)">
            <UInput v-bind="numericField(c, k, 'inventory')" :name="k + j" class="w-full" />
          </UFormField>
          <UFormField :label="t('remarks')">
            <UFieldGroup class="w-full">
              <UInput v-model="c.remarks" dir="auto" class="grow min-w-0" />
              <UButton type="button" color="error" variant="soft" icon="i-lucide-trash-2"
                :aria-label="t('removeRow')" @click="row.conversions.splice(j, 1)" />
            </UFieldGroup>
          </UFormField>
        </UPageGrid>
        <UButton v-if="row.unitId && availableUnits(row).length" type="button" icon="i-lucide-plus" color="neutral" variant="outline"
          :label="t('addSubUnit')" :disabled="busy || (bulk && row.conversions.length >= 5) || row.conversions.some(c => !c.unitId)"
          @click="row.conversions.push(newConversion())" />
      </template>
    </UCard>
    <UPagination v-if="rows.length > size" v-model:page="page" :total="rows.length" :items-per-page="size" :sibling-count="0" />
    <UButton v-if="bulk || stock" type="button" icon="i-lucide-plus" variant="soft" block :label="t('addRow')"
      :disabled="busy || (bulk && rows.length >= 500)" @click="add" />
    <UButton type="submit" icon="i-lucide-check" block :loading="busy" :disabled="missing"
      :label="t('save') + (bulk || stock ? ' (' + digits(rows.length) + ')' : '')" />
    <UButton type="button" block variant="ghost" color="neutral" :label="t('cancel')" :disabled="busy" @click="emit('cancel')" />
  </UForm>
  <UButton v-else type="button" :label="t('cancel')" @click="emit('cancel')" />
</template>
