<script setup>
import { computed, defineAsyncComponent, onMounted, onUnmounted, ref, watch } from 'vue'
import { useRouter } from '#imports'
import { reportIcons } from './routes'
import { useToast } from '#imports'
import { calendar, language, applySettings } from './preferences'
import { digits, displayValue } from './numberFormat'
import { calendarDate, formatDate, timeZone } from './calendar'
import { rtl, t } from './locale'
import WorkspaceShell from './WorkspaceShell.vue'
import UserEditor from './UserEditor.vue'
import SettingsSetup from './SettingsSetup.vue'
import InventoryList from './InventoryList.vue'
import AccountOperation from './AccountOperation.vue'
import CompanyInformation from './CompanyInformation.vue'
import { accountListing } from './accountAmounts.js'

const props = defineProps({ session: { type: Object, required: true }, logoutError: String })
const emit = defineEmits(['logout', 'reload'])
const AccountCreation = defineAsyncComponent(() => import('./AccountCreation.vue'))
const accountEditor = ref(null)
const inventoryKeys = ['warehouses', 'categories', 'units']
const inventoryLists = computed(() => inventoryKeys.filter(can))
const accountSections = ['accounts', 'accountManagement', 'contributors']
const sortable = computed(() => accountSections.includes(section.value))
const accountAction = ref()
function accountActions(row) {
  const actions = []
  function add(key, icon, run = () => { accountAction.value = { row, key } }) {
    actions.push({ label: t(key), icon: 'i-lucide-' + icon, onSelect: run })
  }
  if (canUpdate(row)) add('updateAccount', 'pencil', () => { accountEditor.value = row })
  add('balance', 'wallet')
  if (canUpdate(row)) {
    if (row.accountType === 9) add('salary', 'banknote')
    if (row.accountType === 8) add('shares', 'chart-pie')
    add(row.isActive ? 'deactivate' : 'activate', row.isActive ? 'circle-pause' : 'circle-play')
  }
  return actions
}
const BulkAccounts = defineAsyncComponent(() => import('./BulkAccounts.vue'))
const canBulkAdd = computed(() => panel.value?.canCreateAccount && ['accounts', 'accountManagement'].includes(section.value))
const accountTitle = computed(() => {
  if (!accountEditor.value) return section.value
  if (accountEditor.value.bulk) return 'bulkAccounts'
  return accountEditor.value.id ? 'updateAccount' : 'createAccount'
})
function canUpdate(row) {
  return sortable.value && panel.value.canCreateAccount &&
    row.accountType >= 1 && row.accountType <= 9 &&
    (row.accountType !== 8 || panel.value.canViewContributors)
}
const CurrencySettings = defineAsyncComponent(() => import('./CurrencySettings.vue'))
const Messaging = defineAsyncComponent(() => import('./MessagingPanel.vue'))
const InventoryItems = defineAsyncComponent(() => import('~~/src/InventoryItems.vue'))
const StockHistory = defineAsyncComponent(() => import('~~/src/StockHistory.vue'))
const StockItems = defineAsyncComponent(() => import('~~/src/StockItems.vue'))
const ItemPrices = defineAsyncComponent(() => import('./ItemPrices.vue'))
const BackupRestore = defineAsyncComponent(() => import('./BackupRestore.vue'))
const UserProfile = defineAsyncComponent(() => import('~~/src/UserProfile.vue'))
const Purchases = defineAsyncComponent(() => import('./PurchaseWorkspace.vue'))
const Reports = defineAsyncComponent(() => import('./ReportWorkspace.vue'))
const router = useRouter()
const requested = computed(() => router.currentRoute.value.name)
const AccountingTransactions = defineAsyncComponent(() => import('./AccountingTransactions.vue'))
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
  home: 'house', messages: 'messages-square', sales: 'receipt-text', newSale: 'shopping-basket', purchases: 'shopping-cart', newPurchase: 'shopping-bag', journal: 'book-open', itemPrices: 'tags',
  items: 'package', stock: 'boxes', minAlerts: 'triangle-alert', stockHistory: 'history', inventorySetup: 'warehouse',
  accountManagement: 'contact-round', accounts: 'landmark', contributors: 'chart-pie',
  ...reportIcons,
  activity: 'history', users: 'users', settings: 'settings-2', currencies: 'coins',
  backupRestore: 'database-backup',
  companyInformation: 'building-2',
  profile: 'user-round',
}
const fields = {

  sales: ['number', 'date', 'account', 'totalAmount', 'receivedAmount', 'remainingAmount', 'currency'],
  journal: ['date', 'account', 'debit', 'credit', 'balance', 'currency', 'remarks'],
  items: ['name', 'sku', 'category', 'minimumQuantity', 'isActive'],
  stock: ['name', 'sku', 'warehouse', 'quantity'],
  warehouses: ['name', 'id', 'description', 'isActive'],
  accounts: ['name', 'code', 'id', 'accountType', 'isActive', 'date'],
  accountManagement: ['name', 'code', 'id', 'accountType', 'firstPhone', 'secondPhone', 'nic', 'email', 'address', 'isActive', 'date'],
  users: ['name', 'userName', 'role', 'isActive'],
  activity: ['date', 'userName', 'action', 'details'],
}
fields.purchases = fields.sales
fields.contributors = fields.accountManagement
const accountTypes = ref([])
const accountType = ref(0)
const sortKey = ref('date')
const descending = ref(true)
const typeOptions = computed(() => [
  { value: 0, label: t('allAccountTypes') },
  ...accountTypes.value.map(value => ({ value, label: t('type' + value) })),
])
const sortOptions = computed(() => fields[section.value].map(value => ({ value, label: t(value) })))
const visibleRows = computed(() => sortable.value ? accountListing(
  rows.value.filter(row => !accountType.value || row.accountType === accountType.value), fields[section.value],
  display, search.value, sortKey.value, descending.value, language.value,
) : rows.value)
function sortRecords(key) {
  descending.value = key === sortKey.value ? !descending.value : key === 'date'
  sortKey.value = key
}
const icon = key => 'i-lucide-' + icons[key]
const can = key => panel.value?.grants.includes(key)
const side = computed(() => rtl.value ? 'right' : 'left')
const overview = computed(() => section.value === 'home')
const sections = computed(() => Object.keys(icons).filter(key => can(key)))
const metrics = computed(() => Object.keys(panel.value?.counts || {}).filter(key => key !== 'activity').slice(0, 4))
const table = computed(() => overview.value ? (can('activity') ? 'activity' : metrics.value[0]) : section.value)
const number = value => digits(value)
function date(value) {
  const utc = new Date(value.endsWith('Z') ? value : value + 'Z')
  const iso = new Intl.DateTimeFormat('sv-SE', { timeZone }).format(utc)
  return digits(formatDate(calendarDate(iso, calendar.value), language.value))
}
const today = computed(() => date(new Date().toISOString()))
const canEdit = computed(() => can('editUser') || can('assign'))
const editable = row => canEdit.value && row.canEdit
function display(key, value) {
  if (value == null || value === '') return '—'
  if (key === 'date') return date(value)
  if (key === 'role') return t(value)
  if (key === 'accountType') return t('type' + value)
  if (key === 'isActive') return t(value ? 'active' : 'inactive')
  if (key === 'action' && value === 'سیسټم ته ننوتل') return t('signIn')
  if (key === 'details' && value === 'یوزر سیسټم ته داخل سو.') return t('loginRecorded')
  if (key === 'action' && /^(warehouses|categories|units)\./.test(value)) return value.split('.').map(t).join(' · ')
  if (key === 'action') return t(value)
  return displayValue(key, value)
}
const columns = computed(() => {
  const result = (fields[table.value] || []).map(key => ({
    accessorKey: key, header: t(key), cell: ({ getValue }) => display(key, getValue()),
  }))
  if (sortable.value || (table.value === 'users' && canEdit.value)) {
    result.push({ id: 'edit', header: t('action') })
  }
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
    if (inventoryKeys.some(k => result.grants.includes(k))) result.grants.push('inventorySetup')
    if (result.grants.includes('purchases')) result.grants.push('newPurchase')
    if (result.grants.includes('sales')) result.grants.push('newSale')
    if (result.grants.includes('accounts')) result.grants.push('accountManagement')
    if (result.canViewContributors) result.grants.push('contributors')
    if (editor.value && panel.value.grants.join() !== result.grants.join()) editor.value = null
    result.logoVersion = logoVersion
    panel.value = result
    const key = requested.value
    if (!Object.hasOwn(icons, key) || (key !== 'home' && !can(key))) {
      section.value = 'home'
      toast.add({ title: t('denied'), color: 'warning' })
      await router.replace({ name: 'home' })
      return
    } else section.value = key
    if (fields[table.value] && !['items', 'stock', 'journal', 'purchases', 'sales', 'activity'].includes(section.value)) await fetchRows(ticket)
  } catch (e) {
    if (version === ticket) error.value = e.message
  } finally {
    if (version === ticket) loading.value = false
  }
}
async function fetchRows(ticket) {
  const query = new URLSearchParams({ page: page.value, search: search.value })
  if (sortable.value) {
    query.delete('search')
    query.set('full', 'true')
  }
  const data = await api('/records/' + table.value + '?' + query)
  if (ticket !== version) return
  if (data.types) accountTypes.value = data.types
  total.value = data.total
  rows.value = overview.value ? data.rows.slice(0, 6) : sortable.value
    ? data.rows.map(row => ({ ...row, ...row.contact })) : data.rows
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
function destination(key) {
  return { name: inventoryKeys.includes(key) ? 'inventorySetup' : key }
}
function navigate(key) {
  return router.push(destination(key))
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
function accountSaved(account) {
  const updated = !!accountEditor.value.id
  accountEditor.value = null
  if (!updated) {
    search.value = ''
    page.value = 1
  }
  toast.add({ title: t(account.count ? 'bulkSaved' : updated ? 'accountUpdated' : 'accountCreated'),
    description: account.count ? number(account.count) : account.code + ' · ' + account.name, color: 'success' })
  refresh()
}
function route() {
  accountType.value = 0
  accountAction.value = null
  const accounts = accountSections.includes(requested.value)
  sortKey.value = 'id'
  descending.value = accounts && requested.value === 'accountManagement'
  accountEditor.value = null
  editor.value = null
  formError.value = ''
  search.value = ''
  page.value = 1
  clearTimeout(timeout)
  refresh()
}
watch(search, () => {
  clearTimeout(timeout)
  if (!sortable.value && !overview.value && section.value === requested.value) {
    timeout = setTimeout(() => { page.value = 1; updateList() }, 300)
  }
})
function paginate(value) {
  page.value = value
  updateList()
}
watch(requested, route, { immediate: true })
onMounted(() => {
  badgeTimer = setInterval(updateBadge, 4000)
})
onUnmounted(() => {
  clearTimeout(timeout)
  clearInterval(badgeTimer)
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
let logoVersion = 0
function companySaved() {
  logoVersion++
  refresh()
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
  <WorkspaceShell :key="side" :panel="panel" :session="session" :section="section" :icons="icons"
    @navigate="navigate" @refresh="refresh" @logout="emit('logout')">
    <UAlert v-if="error" color="error" :title="t(error === 'denied' ? error : 'error')"
      :actions="[{ label: t('retry'), onClick: refresh }]" />
    <UProgress v-else-if="!panel" :aria-label="t('loading')" />
    <Messaging v-else-if="section === 'messages' && can('messages')" :token="session.csrfToken" :date="date"
      @unread="panel.unread = $event" @reload="emit('reload')" />
    <UContainer v-else class="w-full space-y-6 px-0 sm:px-0 lg:px-0">
      <UPageCard v-if="!overview" variant="naked" :title="t(accountTitle)" :ui="{ title: 'text-xl font-semibold' }" />
      <template v-if="overview">
        <UPageCard variant="naked" :title="panel.company" :description="t('welcome') + (rtl ? '، ' : ', ') + session.userName"
          :ui="{ title: 'text-2xl font-semibold tracking-tight' }" />
        <UBadge :label="today" icon="i-lucide-calendar-days" variant="subtle" />
        <UPageGrid v-if="metrics.length" class="grid-cols-2 sm:grid-cols-2 lg:grid-cols-2 xl:grid-cols-4 gap-4">
          <UPageCard v-for="key in metrics" :key="key" :title="t(key)" :icon="icon(key === 'warehouses' ? 'inventorySetup' : key)"
            :description="number(panel.counts[key])" :to="destination(key)" class="bg-elevated"
            :ui="{ container: 'gap-3 sm:p-5', leading: 'rounded-lg p-2 bg-primary/10', title: 'text-sm text-muted', description: 'text-3xl font-semibold text-highlighted tabular-nums' }" />
        </UPageGrid>
        <UAlert v-if="!sections.length" icon="i-lucide-lock-keyhole" :title="t('noAccess')" />
        <UButton v-if="!table && can('messages')" :label="t('messages')" :icon="icon('messages')" @click="navigate('messages')" />
        <UButton v-if="!table && can('settings')" :label="t('settings')" :icon="icon('settings')" @click="navigate('settings')" />
      </template>
      <ItemPrices v-if="section === 'itemPrices'" :panel="panel" :token="session.csrfToken" @reload="emit('reload')" />
      <Reports v-else-if="reportIcons[section] || section === 'activity'" :key="section" :report="section" :panel="panel" @reload="emit('reload')" />
      <Purchases v-else-if="['purchases', 'newPurchase', 'sales', 'newSale'].includes(section)" :key="section"
        :sale="['sales', 'newSale'].includes(section)" :creating="['newSale', 'newPurchase'].includes(section)"
        :panel="panel" :token="session.csrfToken" @reload="emit('reload')" @navigate="navigate" />
      <AccountingTransactions v-else-if="section === 'journal'" :panel="panel" :token="session.csrfToken" @reload="emit('reload')" />
      <StockItems v-else-if="section === 'stock' || section === 'minAlerts'" :key="section" :alerts="section === 'minAlerts'"
        :panel="panel" :token="session.csrfToken" @reload="emit('reload')" />
      <StockHistory v-else-if="section === 'stockHistory'" :panel="panel" :token="session.csrfToken" @reload="emit('reload')" />
      <InventoryItems v-else-if="section === 'items'" :panel="panel" :token="session.csrfToken" @reload="emit('reload')" />
      <template v-else-if="section === 'inventorySetup'">
        <InventoryList v-for="key in inventoryLists" :key="key" :section="key" :panel="panel"
          :token="session.csrfToken" @reload="emit('reload')" />
      </template>
      <BulkAccounts v-else-if="accountEditor?.bulk && canBulkAdd" :contacts-only="section === 'accountManagement'"
        :token="session.csrfToken" @cancel="accountEditor = null" @saved="accountSaved" @reload="emit('reload')" />
      <AccountCreation v-else-if="accountEditor && sortable && panel.canCreateAccount" :section="section"
        :account-id="accountEditor.id" :token="session.csrfToken" @cancel="accountEditor = null" @saved="accountSaved" @reload="emit('reload')" />
      <UserProfile v-else-if="section === 'profile'" :panel="panel" :session="session" :display="display" @reload="emit('reload')" />
      <CompanyInformation v-else-if="section === 'companyInformation'" :key="panel.logoVersion"
        :company="panel.companyInfo" :token="session.csrfToken" @saved="companySaved" @reload="emit('reload')" />
      <BackupRestore v-else-if="section === 'backupRestore'" :token="session.csrfToken" @reload="emit('reload')" />
      <CurrencySettings v-else-if="section === 'currencies'" :token="session.csrfToken"
        :editable="panel.canManageCurrencies" @reload="emit('reload')" />
      <UCard v-else-if="section === 'settings' && session.settings" class="max-w-2xl bg-elevated">
        <SettingsSetup :settings="session.settings" :busy="saving" :failed="!!formError"
          editing :readonly="!can('editSettings')" @save="save($event, true)" />
      </UCard>
      <UCard v-else-if="fields[table]" class="min-w-0 overflow-hidden bg-elevated"
        :ui="{ body: 'p-0 sm:p-0', header: 'flex flex-wrap items-center justify-between gap-3', footer: 'flex flex-wrap items-center justify-between gap-3' }">
        <template #header>
          <UPageCard v-if="overview" variant="naked" :title="t(table === 'activity' ? 'recent' : table)" />
          <UInput v-else v-model="search" dir="auto" icon="i-lucide-search" :placeholder="t('search')"
            :aria-label="t('search')" maxlength="120" class="w-full sm:w-64" />
          <template v-if="sortable">
            <USelect v-if="section !== 'contributors'" :model-value="accountType" :items="typeOptions" icon="i-lucide-list-filter"
              :aria-label="t('accountType')" class="w-full sm:w-56"
              @update:model-value="accountType = $event" />
            <UFieldGroup class="w-full md:hidden">
              <USelect :model-value="sortKey" :items="sortOptions" :aria-label="t('sortBy')"
                class="grow" icon="i-lucide-arrow-up-down" @update:model-value="sortRecords" />
              <UButton color="neutral" variant="outline" :icon="descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'"
                :label="t(descending ? 'descending' : 'ascending')" @click="sortRecords(sortKey)" />
            </UFieldGroup>
          </template>
          <UButton v-if="overview" :label="t('viewAll')" variant="link" :trailing-icon="rtl ? 'i-lucide-arrow-left' : 'i-lucide-arrow-right'" @click="navigate(table)" />
          <template v-else-if="sortable && panel.canCreateAccount">
            <UButton v-if="canBulkAdd" icon="i-lucide-list-plus" variant="soft" :label="t('bulkAccounts')" @click="accountEditor = { bulk: true }" />
            <UButton icon="i-lucide-plus" :label="t('createAccount')" @click="accountEditor = {}" />
          </template>
          <UButton v-else-if="section === 'users' && can('createUser')" icon="i-lucide-user-plus" :label="t('createUser')" @click="edit()" />
          <UBadge v-else-if="['journal','sales','purchases'].includes(section)" variant="subtle"
            :label="t(can('allRecords') ? 'all' : 'own')" />
        </template>
        <UPageList v-if="visibleRows.length" divide class="md:hidden">
          <UPageCard v-for="(row, index) in visibleRows" :key="row.id ?? index" variant="naked" class="p-4"
            :ui="{ container: 'gap-2', footer: 'pt-0 flex flex-wrap gap-2 items-center' }"
            :title="String(display(fields[table][0], row[fields[table][0]]))">
            <template v-if="table === 'users'" #title>
              <UUser :name="row.name" :avatar="{ alt: row.name, src: row.profilePhoto ? '/api/profile/photo/' + row.profilePhoto : undefined }" />
            </template>
            <template #footer>
              <UDropdownMenu v-if="sortable && row.accountType !== 10" :items="accountActions(row)">
                <UButton icon="i-lucide-ellipsis" variant="soft" size="sm" :label="t('action')" />
              </UDropdownMenu>
              <UBadge v-for="key in fields[table].slice(1)" :key="key" color="neutral" variant="subtle"
                class="whitespace-normal break-all" :label="t(key) + ' · ' + (key === 'isActive' ? t(row[key] ? 'active' : 'inactive') : display(key, row[key]))" />
              <UButton v-if="table === 'users' && editable(row)" :label="t(can('editUser') ? 'editUser' : 'assign')"
                variant="soft" size="sm" icon="i-lucide-pencil" @click="edit(row)" />
            </template>
          </UPageCard>
        </UPageList>
        <UTable :class="visibleRows.length ? 'hidden md:block' : ''" :data="visibleRows" :columns="columns" :loading="loading" :empty="t('empty')"
          :ui="{ th: 'bg-muted text-start', td: 'text-start max-w-80 whitespace-normal break-words' }">
          <template v-for="key in sortable ? fields[section] : []" :key="key" #[`${key}-header`]>
            <UButton variant="ghost" :color="sortKey === key ? 'primary' : 'neutral'" class="-ms-2"
              :label="t(key)" :trailing-icon="sortKey !== key ? 'i-lucide-arrow-up-down' : descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'"
              @click="sortRecords(key)" />
          </template>
          <template v-if="table === 'users'" #name-cell="{ row }">
            <UUser :name="row.original.name" :avatar="{ alt: row.original.name, src: row.original.profilePhoto ? '/api/profile/photo/' + row.original.profilePhoto : undefined }" />
          </template>
          <template #isActive-cell="{ row }">
            <UBadge variant="subtle" :color="row.original.isActive ? 'success' : 'neutral'"
              :label="t(row.original.isActive ? 'active' : 'inactive')" />
          </template>
          <template #edit-cell="{ row }">
            <UDropdownMenu v-if="sortable && row.original.accountType !== 10" :items="accountActions(row.original)">
              <UButton icon="i-lucide-ellipsis" variant="soft" size="sm" :label="t('action')" />
            </UDropdownMenu>
            <UButton v-else-if="table === 'users' && editable(row.original)" icon="i-lucide-pencil" variant="ghost"
              :aria-label="t('editUser') + ' ' + row.original.userName" @click="edit(row.original)" />
          </template>
        </UTable>
        <template v-if="!overview" #footer>
          <UBadge color="neutral" variant="soft" :label="t('records') + ' · ' + number(sortable ? visibleRows.length : total)" />
          <UPagination v-if="!sortable && total > 15" :page="page" :total="total" :items-per-page="15"
            :sibling-count="0" :show-edges="false" size="sm" @update:page="paginate" />
        </template>
      </UCard>
    </UContainer>
  </WorkspaceShell>
  <AccountOperation v-if="accountAction" :action="accountAction" :token="session.csrfToken" :date="date"
    @close="accountAction = null" @reload="emit('reload')" @saved="refresh" />
    <UserEditor v-if="editor" :user="editor" :panel="panel" :busy="saving" :error="formError"
      @close="editor = null" @save="save" />

</template>

