<script setup>
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { useColorMode } from '#imports'
import { t } from './locale'

const props = defineProps({
  panel: Object, session: Object, section: String, icons: Object, today: String,
})
const emit = defineEmits(['navigate', 'logout', 'refresh'])
const mobile = ref(false)
const dialog = ref('')
const mode = useColorMode()
const can = key => props.panel?.grants.includes(key)
const name = computed(() => props.panel?.profile?.name?.trim() || props.session.userName)
const groups = [
  ['accounts', 'i-lucide-user-round', ['accounts']],
  ['Inventory', 'i-lucide-warehouse', ['items', 'inventorySetup', 'stock', 'stockHistory', 'minAlerts']],
  ['Accounting', 'i-lucide-book-open', ['journal', 'itemPrices']],
  ['Purchases', 'i-lucide-shopping-cart', ['purchases', 'newPurchase']],
  ['Sales', 'i-lucide-receipt-text', ['sales', 'newSale']],
  ['Reports', 'i-lucide-chart-no-axes-combined', [
    'SalesDashboard', 'PurchasesDashboard', 'AccountBalancesDashboard', 'BalanceSheet',
    'StockCard', 'WarehouseActivity', 'ItemTradeHistory', 'PaymentRegister', 'CreditTrades', 'AccountStatement', 'activity',
  ]],
  ['Settings', 'i-lucide-settings', ['settings', 'currencies', 'users']],
]
function go(key) {
  dialog.value = ''
  mobile.value = false
  emit('navigate', key)
}
function page(key) {
  return {
    label: t(key), icon: 'i-lucide-' + props.icons[key], active: props.section === key,
    to: { name: key },
    onSelect: () => { mobile.value = false; dialog.value = '' },
  }
}
const navigation = computed(() => {
  const links = [page('home')]
  if (can('messages')) links.push({ ...page('messages'), badge: props.panel.unread || undefined })
  for (const [key, icon, destinations] of groups) {
    const children = destinations.filter(can).map(page)
    if (!children.length) continue
    const active = children.some(item => item.active)
    links.push({ label: t(key), icon, children, active, defaultOpen: active })
  }
  return links
})
const results = computed(() => [{
  id: 'pages', label: t('work'),
  items: Object.keys(props.icons).filter(key => key === 'home' || can(key)).map(page),
}])
const accountMenu = computed(() => [
  [
    { label: t('profile'), icon: 'i-lucide-user-round', onSelect: () => { dialog.value = 'profile' } },
    ...(can('activity') ? [page('activity')] : []),
    { label: t('refresh'), icon: 'i-lucide-refresh-cw', onSelect: () => emit('refresh') },
  ],
  [{ label: t('signOut'), color: 'error', icon: 'i-lucide-log-out', onSelect: () => { dialog.value = 'logout' } }],
])
const themes = computed(() => ['light', 'dark', 'system'].map(key => ({
  label: t(key), icon: { light: 'i-lucide-sun', dark: 'i-lucide-moon', system: 'i-lucide-monitor' }[key],
  type: 'checkbox', checked: mode.preference === key, onUpdateChecked: () => { mode.preference = key },
})))
function keyboard(event) {
  if (event.key === 'Escape') mobile.value = false
  if ((event.ctrlKey || event.metaKey) && event.code === 'KeyK') {
    event.preventDefault()
    if (!document.querySelector('[role="dialog"]')) dialog.value = 'search'
  }
}
onMounted(() => window.addEventListener('keydown', keyboard))
onUnmounted(() => window.removeEventListener('keydown', keyboard))
watch(() => props.section, () => { mobile.value = false })
</script>

<template>
  <UDashboardGroup class="flex-col">
    <UDashboardNavbar :toggle="false" class="z-10 h-auto min-h-17 flex-wrap gap-y-2 bg-elevated py-2.5 shadow-xs"
      :ui="{ left: 'w-full sm:flex-1 justify-between sm:justify-start', right: 'ms-auto gap-2' }">
      <template #left>
        <UButton class="lg:hidden" color="neutral" variant="ghost" size="xl"
          :icon="mobile ? 'i-lucide-x' : 'i-lucide-menu'" :aria-label="t(mobile ? 'close' : 'open')"
          aria-controls="workspace-navigation" :aria-expanded="mobile" @click="mobile = !mobile" />
        <UButton color="neutral" variant="link" class="min-w-0 p-0" :aria-label="t('home')" @click="go('home')">
          <UUser :name="panel?.company" :avatar="{ src: panel?.hasLogo ? '/api/panel/logo' : undefined, icon: 'i-lucide-building-2', class: 'rounded-xl ring ring-default bg-primary/10' }"
            size="xl" :ui="{ name: 'truncate text-lg font-bold max-w-[52vw] sm:max-w-[30vw]' }" />
        </UButton>
      </template>
      <template #right>
        <UButton color="neutral" variant="outline" icon="i-lucide-search" :aria-label="t('searchPages')"
          aria-keyshortcuts="Control+k Meta+k" class="h-10 rounded-lg px-3 sm:min-w-48" @click="dialog = 'search'">
          <template #default><UBadge variant="soft" color="neutral" class="hidden sm:inline-flex bg-transparent p-0 text-sm" :label="t('searchPages')" /></template>
          <template #trailing><UKbd class="hidden sm:inline-flex ms-auto" dir="ltr">Ctrl K</UKbd></template>
        </UButton>
        <UButton v-if="can('messages')" color="neutral" variant="outline" class="size-10 justify-center rounded-lg"
          :aria-label="t('messages')" :title="t('messages')" @click="go('messages')">
          <UChip :show="!!panel?.unread" :text="panel?.unread" color="error" size="lg">
            <UIcon name="i-lucide-messages-square" class="size-5 text-primary" />
          </UChip>
        </UButton>
        <UDropdownMenu :items="themes" :content="{ align: 'end' }">
          <UButton color="neutral" variant="outline" :aria-label="t('theme')" :title="t('theme')"
            :icon="mode.value === 'dark' ? 'i-lucide-sun' : 'i-lucide-moon'" class="size-10 justify-center rounded-lg text-primary" />
        </UDropdownMenu>
        <UDropdownMenu :items="accountMenu" :content="{ align: 'end' }" :ui="{ content: 'min-w-48' }">
          <UButton color="neutral" variant="outline" class="h-11 rounded-lg px-2" :aria-label="t('profile')">
            <UUser :name="name" :description="t(session.role)" :avatar="{ alt: name, class: 'rounded-md bg-primary/10' }"
              :ui="{ wrapper: 'hidden xl:block text-start', name: 'max-w-40 truncate', description: 'text-xs' }" />
          </UButton>
        </UDropdownMenu>
      </template>
    </UDashboardNavbar>
    <UContainer class="flex min-h-0 max-w-none flex-1 flex-col px-0 sm:px-0 lg:flex-row lg:px-0">
      <UContainer id="workspace-navigation" as="aside" :class="mobile ? 'block' : 'hidden'"
        class="max-h-[65dvh] max-lg:rounded-xl max-lg:ring-1 max-lg:ring-default max-lg:my-2 max-lg:w-[calc(100%-1.5rem)] shrink-0 overflow-y-auto border-b border-default bg-elevated px-3 py-3 sm:px-3 lg:block lg:max-h-none lg:w-61 lg:border-e lg:border-b-0 lg:px-3 lg:py-4">
        <UNavigationMenu :key="section + navigation.length" orientation="vertical" :items="navigation"
          :ui="{ list: 'gap-1', link: 'min-h-11 px-3 py-2 gap-2.5 font-semibold rounded-lg data-[active]:bg-primary/10 data-[active]:border-s-3 data-[active]:border-primary',
            linkTrailingIcon: 'size-4',
            childLink: 'items-center py-2.5 gap-2', childLinkIcon: 'size-4' }">
          <template #item-leading="{ item }">
            <UAvatar :icon="item.icon" size="sm" class="rounded-lg bg-primary/10" :ui="{ icon: 'text-primary size-4.5' }" />
          </template>
        </UNavigationMenu>
      </UContainer>
      <UDashboardPanel id="workspace" class="min-h-0">
        <template #body><slot /></template>
      </UDashboardPanel>
    </UContainer>
    <UModal :open="dialog === 'search'" :title="t('searchPages')" @update:open="!$event && (dialog = '')">
      <template #content>
        <UCommandPalette :groups="results" :placeholder="t('searchPages')" :input="{ dir: 'auto' }" close
          @update:open="dialog = ''" />
      </template>
    </UModal>
    <UModal :open="dialog === 'profile'" :title="t('profile')" @update:open="!$event && (dialog = '')">
      <template #body>
        <UUser :name="name" :description="t(session.role)" :avatar="{ alt: name }" size="xl" />
        <UPageCard variant="naked" class="mt-4" :title="session.userName" :description="panel?.profile?.email" />
        <UBadge class="mt-4" :label="today" icon="i-lucide-calendar-days" variant="subtle" />
      </template>
    </UModal>
    <UModal :open="dialog === 'logout'" :title="t('signOut')" :description="t('confirmLogout')"
      @update:open="!$event && (dialog = '')">
      <template #footer>
        <UButton color="neutral" variant="outline" :label="t('cancel')" @click="dialog = ''" />
        <UButton color="error" :label="t('signOut')" @click="dialog = ''; emit('logout')" />
      </template>
    </UModal>
  </UDashboardGroup>
</template>

