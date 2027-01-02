export const reportIcons = {
  SalesDashboard: 'chart-column-increasing',
  PurchasesDashboard: 'chart-column',
  AccountBalancesDashboard: 'wallet',
  BalanceSheet: 'scale',
  StockCard: 'clipboard-list',
  WarehouseActivity: 'warehouse',
  ItemTradeHistory: 'history',
  PaymentRegister: 'banknote',
  CreditTrades: 'hand-coins',
  AccountStatement: 'file-text',
}

export const sectionPaths = {
  home: '/',
  profile: '/profile',
  messages: '/messages',
  accounts: '/accounts',
  accountManagement: '/account',
  contributors: '/account/contributors',
  items: '/inventory',
  inventorySetup: '/inventory/setup',
  stock: '/inventory/stock-items',
  stockHistory: '/inventory/stock-history',
  minAlerts: '/inventory/minimum-stock-alerts',
  journal: '/accounting/transactions',
  itemPrices: '/accounting/item-prices',
  purchases: '/purchases',
  newPurchase: '/purchases/new',
  sales: '/sales',
  newSale: '/sales/new',
  ...Object.fromEntries(Object.keys(reportIcons).map(key => [
    key, '/reports/' + key.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase(),
  ])),
  activity: '/reports/activity',
  settings: '/settings',
  users: '/settings/users',
  currencies: '/settings/currencies',
  companyInformation: '/settings/company-information',
  backupRestore: '/settings/backup-restore',
}

export const authPaths = {
  login: '/login',
  setup: '/setup',
  company: '/setup/company',
  preferences: '/setup/settings',
}

export function legacySection(hash) {
  const key = hash.slice(1)
  if (['warehouses', 'categories', 'units'].includes(key)) return 'inventorySetup'
  return Object.hasOwn(sectionPaths, key) ? key : null
}

// Only known page names can be carried through login and first-run setup.
export function sessionRedirect(session, route) {
  if (!session) return
  const required = session.setupRequired ? 'setup'
    : !session.userName ? 'login'
      : session.companyRequired ? 'company'
        : session.settingsRequired ? 'preferences' : null
  const target = Object.hasOwn(sectionPaths, route.name) ? route.name : route.query.next
  const next = typeof target === 'string' && Object.hasOwn(sectionPaths, target) ? target : 'home'
  if (required) {
    if (route.name !== required) return { name: required, query: next === 'home' ? {} : { next } }
  } else if (!Object.hasOwn(sectionPaths, route.name)) return { name: next }
}
