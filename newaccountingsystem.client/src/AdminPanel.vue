<script setup>
import { computed, defineAsyncComponent, onMounted, onUnmounted, ref, watch } from 'vue'
import { useToast } from '#imports'
import { calendar, language, applySettings } from './preferences'
import { calendarDate, formatDate, locales, timeZone } from './calendar'
import { rtl, t } from './locale'
import WorkspaceShell from './WorkspaceShell.vue'
import UserEditor from './UserEditor.vue'
import SettingsSetup from './SettingsSetup.vue'

const props = defineProps({ session: { type: Object, required: true }, logoutError: String })
const emit = defineEmits(['logout', 'reload'])
const Messaging = defineAsyncComponent(() => import('./MessagingPanel.vue'))
const toast = useToast()
const panel = ref()

const loading = ref(false)
const error = ref('')
const rows = ref([])
const total = ref(0)
const page = ref(1)
const search = ref('')
const editor = ref()
const saving = ref(false)
const formError = ref('')
const section = ref('home')
const icons = {
  home: 'house', messages: 'messages-square', sales: 'receipt-text', purchases: 'shopping-cart', journal: 'book-open',
  items: 'package', stock: 'boxes', warehouses: 'warehouse', accounts: 'contact-round',
  activity: 'history', users: 'users', settings: 'settings-2',
}
const fields = {

  sales: ['number', 'date', 'account', 'totalAmount', 'receivedAmount', 'remainingAmount', 'currency'],
  journal: ['date', 'account', 'debit', 'credit', 'balance', 'currency', 'remarks'],
  items: ['name', 'sku', 'category', 'minimumQuantity', 'isActive'],
  stock: ['name', 'sku', 'warehouse', 'quantity'],
  warehouses: ['name', 'description', 'isActive'],
  accounts: ['name', 'code', 'isActive', 'date'],
  users: ['name', 'userName', 'role', 'isActive'],
  activity: ['date', 'userName', 'action', 'details'],
}
fields.purchases = fields.sales
const icon = key => 'i-lucide-' + icons[key]
const can = key => panel.value?.grants.includes(key)
const side = computed(() => rtl.value ? 'right' : 'left')
const overview = computed(() => section.value === 'home')
const sections = computed(() => Object.keys(icons).filter(key => can(key)))
const metrics = computed(() => Object.keys(panel.value?.counts || {}).filter(key => key !== 'activity').slice(0, 4))
const table = computed(() => overview.value ? (can('activity') ? 'activity' : metrics.value[0]) : section.value)
const formatter = computed(() => new Intl.NumberFormat(locales[language.value], { maximumFractionDigits: 8 }))
const number = value => formatter.value.format(value)
function date(value) {
  const utc = new Date(value.endsWith('Z') ? value : value + 'Z')
  const iso = new Intl.DateTimeFormat('sv-SE', { timeZone }).format(utc)
  return formatDate(calendarDate(iso, calendar.value), language.value)
}
const today = computed(() => date(new Date().toISOString()))
const canEdit = computed(() => can('editUser') || can('assign'))
const editable = row => canEdit.value && row.canEdit
function display(key, value) {
  if (value == null || value === '') return '—'
  if (key === 'date') return date(value)
  if (key === 'role') return t(value)
  if (key === 'action' && value === 'سیسټم ته ننوتل') return t('signIn')
  if (key === 'details' && value === 'یوزر سیسټم ته داخل سو.') return t('loginRecorded')
  if (key === 'action') return t(value)
  return typeof value === 'number' && key !== 'number' ? number(value) : value
}
const columns = computed(() => {
  const result = (fields[table.value] || []).map(key => ({
    accessorKey: key, header: t(key), cell: ({ getValue }) => display(key, getValue()),
  }))
  if (table.value === 'users' && canEdit.value) result.push({ id: 'edit', header: t('action') })
  return result
})

async function api(path = '', data, root = '/api/panel') {
  const response = await fetch(root + path, data ? {
    method: 'POST',
    headers: { 'X-CSRF-TOKEN': props.session.csrfToken, 'Content-Type': 'application/json' },
    body: JSON.stringify(data),
  } : {})
  if (response.status === 401) emit('reload')
  if (!response.ok) throw new Error(({ 400: 'invalid', 403: 'denied', 409: 'duplicate' })[response.status] || 'error')
  if (response.status !== 204) return response.json()
}

watch(() => props.session, () => {
  if (!saving.value) refresh()
})
watch(() => props.logoutError, message => {
  if (message) toast.add({ title: message, color: 'error' })
})
let version = 0
async function refresh() {
  const ticket = ++version
  loading.value = true
  error.value = ''
  rows.value = []
  try {
    const result = await api()
    if (version !== ticket) return
    if (editor.value && panel.value.grants.join() !== result.grants.join()) editor.value = null
    panel.value = result
    const key = location.hash.slice(1) || 'home'
    if (!Object.hasOwn(icons, key) || (key !== 'home' && !can(key))) {
      section.value = 'home'
      history.replaceState(null, '', '#home')
      toast.add({ title: t('denied'), color: 'warning' })
    } else section.value = key
    if (fields[table.value]) await fetchRows(ticket)
  } catch (e) {
    if (version === ticket) error.value = e.message
  } finally {
    if (version === ticket) loading.value = false
  }
}
async function fetchRows(ticket) {
  const query = new URLSearchParams({ page: page.value, search: search.value })
  const data = await api('/records/' + table.value + '?' + query)
  if (ticket !== version) return
  total.value = data.total
  rows.value = overview.value ? data.rows.slice(0, 6) : data.rows
}
let badgeTimer
async function updateBadge() {
  if (document.hidden || !can('messages') || section.value === 'messages') return
  const currentPanel = panel.value
  try {
    const data = await api('/unread', undefined, '/api/messaging')
    if (panel.value === currentPanel && section.value !== 'messages') panel.value.unread = data.unread
  } catch (e) {
    if (e.message === 'denied') refresh()
  }
}
function navigate(key) {

  location.hash = key
}
let timeout
async function updateList() {
  const ticket = ++version
  loading.value = true
  try {
    await fetchRows(ticket)
  } catch {
    if (ticket === version) await refresh()
  } finally {
    if (ticket === version) loading.value = false
  }
}
function route() {
  editor.value = null
  formError.value = ''
  search.value = ''
  page.value = 1
  clearTimeout(timeout)
  refresh()
}
watch(search, () => {
  clearTimeout(timeout)
  if (!overview.value && section.value === location.hash.slice(1)) {
    timeout = setTimeout(() => { page.value = 1; updateList() }, 300)
  }
})
function paginate(value) {
  page.value = value
  updateList()
}
onMounted(() => {
  badgeTimer = setInterval(updateBadge, 4000)
  window.addEventListener('hashchange', route)

  refresh()
})
onUnmounted(() => {
  clearTimeout(timeout)
  clearInterval(badgeTimer)
  window.removeEventListener('hashchange', route)
  version++
})
async function edit(row) {
  formError.value = ''
  try {
    const record = row ? await api('/users/' + encodeURIComponent(row.id)) : {
      firstName: '', lastName: '', userName: '', email: '', role: 'Seller', password: '', isActive: true, grants: [],
    }
    if (table.value === 'users') editor.value = record
  } catch { toast.add({ title: t('denied'), color: 'warning' }) }
}
async function save(data, settings = false) {
  if (saving.value) return
  saving.value = true
  formError.value = ''
  try {
    if (settings) {
      await api('/settings?edit=true', data, '/api/auth')
      applySettings(data)
      emit('reload')
    } else {
      await api('/users', data)
      editor.value = null
      await refresh()
    }
    toast.add({ title: t('saved'), color: 'success', icon: 'i-lucide-check' })
  } catch (e) {
    formError.value = ['denied', 'invalid', 'duplicate'].includes(e.message) ? e.message : 'error'
  } finally { saving.value = false }
}
</script>

<template>
  <WorkspaceShell :key="side" :panel="panel" :session="session" :section="section" :icons="icons" :today="today"
    @navigate="navigate" @refresh="refresh" @logout="emit('logout')">
    <UAlert v-if="error" color="error" :title="t(error === 'denied' ? error : 'error')"
      :actions="[{ label: t('retry'), onClick: refresh }]" />
    <UProgress v-else-if="!panel" :aria-label="t('loading')" />
    <Messaging v-else-if="section === 'messages' && can('messages')" :token="session.csrfToken" :date="date"
      @unread="panel.unread = $event" @reload="emit('reload')" />
    <UContainer v-else class="w-full space-y-6 px-0 sm:px-0 lg:px-0">
      <UPageCard v-if="!overview" variant="naked" :title="t(section)" :ui="{ title: 'text-xl font-semibold' }" />
      <template v-if="overview">
        <UPageCard variant="naked" :title="panel.company" :description="t('welcome') + (rtl ? '، ' : ', ') + session.userName"
          :ui="{ title: 'text-2xl font-semibold tracking-tight' }" />
        <UBadge :label="today" icon="i-lucide-calendar-days" variant="subtle" />
        <UPageGrid v-if="metrics.length" class="grid-cols-2 sm:grid-cols-2 lg:grid-cols-2 xl:grid-cols-4 gap-4">
          <UPageCard v-for="key in metrics" :key="key" :title="t(key)" :icon="icon(key)"
            :description="number(panel.counts[key])" :to="'#' + key" class="bg-elevated"
            :ui="{ container: 'gap-3 sm:p-5', leading: 'rounded-lg p-2 bg-primary/10', title: 'text-sm text-muted', description: 'text-3xl font-semibold text-highlighted tabular-nums' }" />
        </UPageGrid>
        <UAlert v-if="!sections.length" icon="i-lucide-lock-keyhole" :title="t('noAccess')" />
        <UButton v-if="!table && can('messages')" :label="t('messages')" :icon="icon('messages')" @click="navigate('messages')" />
        <UButton v-if="!table && can('settings')" :label="t('settings')" :icon="icon('settings')" @click="navigate('settings')" />
      </template>
      <UCard v-if="section === 'settings' && session.settings" class="max-w-2xl bg-elevated">
        <SettingsSetup :settings="session.settings" :busy="saving" :failed="!!formError"
          editing :readonly="!can('editSettings')" @save="save($event, true)" />
      </UCard>
      <UCard v-else-if="fields[table]" class="min-w-0 overflow-hidden bg-elevated"
        :ui="{ body: 'p-0 sm:p-0', header: 'flex flex-wrap items-center justify-between gap-3', footer: 'flex flex-wrap items-center justify-between gap-3' }">
        <template #header>
          <UPageCard v-if="overview" variant="naked" :title="t(table === 'activity' ? 'recent' : table)" />
          <UInput v-else v-model="search" dir="auto" icon="i-lucide-search" :placeholder="t('search')"
            :aria-label="t('search')" maxlength="120" class="w-full sm:w-64" />
          <UButton v-if="overview" :label="t('viewAll')" variant="link" :trailing-icon="rtl ? 'i-lucide-arrow-left' : 'i-lucide-arrow-right'" @click="navigate(table)" />
          <UButton v-else-if="section === 'users' && can('createUser')" icon="i-lucide-user-plus" :label="t('createUser')" @click="edit()" />
          <UBadge v-else-if="['journal','sales','purchases','activity'].includes(section)" variant="subtle"
            :label="t(can('allRecords') ? 'all' : 'own')" />
        </template>
        <UPageList v-if="rows.length" divide class="md:hidden">
          <UPageCard v-for="(row, index) in rows" :key="index" variant="naked" class="p-4"
            :ui="{ container: 'gap-2', footer: 'pt-0 flex flex-wrap gap-2 items-center' }"
            :title="String(display(fields[table][0], row[fields[table][0]]))">
            <template #footer>
              <UBadge v-for="key in fields[table].slice(1)" :key="key" color="neutral" variant="subtle"
                class="whitespace-normal break-all" :label="t(key) + ' · ' + (key === 'isActive' ? t(row[key] ? 'active' : 'inactive') : display(key, row[key]))" />
              <UButton v-if="table === 'users' && editable(row)" :label="t(can('editUser') ? 'editUser' : 'assign')"
                variant="soft" size="sm" icon="i-lucide-pencil" @click="edit(row)" />
            </template>
          </UPageCard>
        </UPageList>
        <UTable :class="rows.length ? 'hidden md:block' : ''" :data="rows" :columns="columns" :loading="loading" :empty="t('empty')"
          :ui="{ th: 'bg-muted text-start', td: 'text-start max-w-80 whitespace-normal break-words' }">
          <template #isActive-cell="{ row }">
            <UBadge variant="subtle" :color="row.original.isActive ? 'success' : 'neutral'"
              :label="t(row.original.isActive ? 'active' : 'inactive')" />
          </template>
          <template #edit-cell="{ row }">
            <UButton v-if="editable(row.original)" icon="i-lucide-pencil" variant="ghost"
              :aria-label="t('editUser') + ' ' + row.original.userName" @click="edit(row.original)" />
          </template>
        </UTable>
        <template v-if="!overview" #footer>
          <UBadge color="neutral" variant="soft" :label="t('records') + ' · ' + number(total)" />
          <UPagination v-if="total > 15" :page="page" :total="total" :items-per-page="15"
            :sibling-count="0" :show-edges="false" size="sm" @update:page="paginate" />
        </template>
      </UCard>
    </UContainer>
  </WorkspaceShell>
    <UserEditor v-if="editor" :user="editor" :panel="panel" :busy="saving" :error="formError"
      @close="editor = null" @save="save" />

</template>

