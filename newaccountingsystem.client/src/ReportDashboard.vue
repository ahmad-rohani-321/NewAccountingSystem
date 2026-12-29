<script setup>
import { computed } from 'vue'
import { localized, t } from './locale'
import { language } from './preferences'
import { reportDate, reportNumber } from './reportFormat'
import ReportTable from './ReportTable.vue'
import ReportChart from './ReportChart.vue'

const props = defineProps({ data: Object, report: String })
const sales = props.report === 'SalesDashboard'
const heading = key => localized(key, language.value, props.report)
const accounts = computed(() => {
  const groups = new Map()
  const series = new Map()
  for (const row of props.data.rows || []) {
    const key = 'currency' + row.currencyId
    series.set(key, { key, label: row.currencyName })
    if (!groups.has(row.accountId)) groups.set(row.accountId, {
      id: row.accountId, label: row.accountName + ' (' + row.code + ')', name: row.accountName,
      code: row.code, type: row.accountTypeID, balances: [],
    })
    const group = groups.get(row.accountId)
    group.balances.push(row)
    group[key] = row.balance
  }
  return { rows: [...groups.values()], categories: [...series.values()] }
})
const metrics = [
  ['completedCount', 'i-lucide-check-check'], ['holdCount', 'i-lucide-pause'],
  ['refundedCount', 'i-lucide-undo-2'], ['stockAffectedCount', 'i-lucide-warehouse'],
]
const count = sales ? 'salesCount' : 'purchasesCount'
const trend = computed(() => props.data.chart.map(row => ({ label: reportDate(row.date), count: row[count] })))
const tables = computed(() => {
  const d = props.data
  const person = sales ? 'customerName' : 'supplierName'
  const staff = sales ? 'sellerName' : 'purchaserName'
  const people = sales ? 'topCustomers' : 'topSuppliers'
  const users = sales ? 'topSellers' : 'topPurchasers'
  const recent = sales ? 'recentSales' : 'recentPurchases'
  return [
    { title: 'currencySummary', columns: ['currency', 'reportCount', 'totalAmount', sales ? 'receivedAmount' : 'paid',
      'remainingAmount', ...sales ? ['profit'] : []],
      rows: d.currencySummary.map(x => [x.currencyName, x[count], x.totalAmount, sales ? x.receivedAmount : x.paidAmount,
        x.remainingAmount, x.profit]) },
    { title: 'topItems', columns: ['item', 'quantity', 'reportCount'],
      rows: d.topItems.map(x => [x.itemName, x.quantity, x[count]]) },
    { title: people, columns: [sales ? 'customer' : 'supplier', 'reportCount'], rows: d[people].map(x => [x[person], x[count]]) },
    { title: users, columns: [sales ? 'reportSeller' : 'reportBuyer', 'reportCount'], rows: d[users].map(x => [x[staff], x[count]]) },
    { title: 'journalActivity', columns: ['transactionType', 'currency', 'reportCount', 'debit', 'credit'],
      rows: d.journalActivity.map(x => ['entry' + x.transactionTypeID, x.currencyName, x.entryCount, x.debit, x.credit]) },
    { title: recent, columns: ['number', 'date', sales ? 'customer' : 'supplier', 'currency', 'totalAmount',
      ...sales ? ['profit'] : ['paid', 'remainingAmount'], 'purchaseStatus'],
      rows: d[recent].map(x => [x.saleNo ?? x.purchaseNo, x.creationDate, x[person], x.currencyName, x.totalAmount,
        ...sales ? [x.profit] : [x.receivedAmount, x.remainingAmount],
        x.isRefunded ? 'refunded' : x.isHolded ? 'held' : 'completedCount']) },
  ]
})
</script>

<template>
  <template v-if="report === 'AccountBalancesDashboard'">
    <ReportChart title="balanceComparison" v-bind="accounts" />
    <UPageGrid class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
      <UPageCard v-for="account in accounts.rows" :key="account.id" :title="account.name"
        :description="[account.code, t('type' + account.type)].join(' · ')" :ui="{ footer: 'flex flex-wrap gap-2' }">
        <template #footer>
          <UBadge v-for="b in account.balances" :key="b.currencyId" variant="soft" class="whitespace-normal tabular-nums"
            :color="b.balance < 0 ? 'error' : b.balance > 0 ? 'success' : 'neutral'"
            :label="[b.currencyName, b.currencySymbole, reportNumber(b.balance)].filter(Boolean).join(' ')" />
        </template>
      </UPageCard>
    </UPageGrid>
  </template>
  <template v-else>
    <UBadge variant="subtle" dir="ltr" icon="i-lucide-calendar-days" :label="reportDate(data.startDate) + ' — ' + reportDate(data.endDate)" />
    <UPageGrid class="grid-cols-2 lg:grid-cols-4 gap-3">
      <UPageCard v-for="[key, icon] in metrics" :key="key" :icon="icon" :title="reportNumber(data[key])" :description="heading(key)"
        :ui="{ title: 'text-2xl tabular-nums', container: 'p-4 sm:p-5' }" />
    </UPageGrid>
    <ReportChart :title="sales ? 'salesTrend' : 'purchaseTrend'" :rows="trend"
      :categories="[{ key: 'count', label: heading(sales ? 'sales' : 'purchases') }]" />
    <UPageGrid v-if="data.currencySummary.length" class="grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3">
      <UPageCard v-for="row in data.currencySummary" :key="row.currencyID" variant="subtle"
        :title="reportNumber(sales ? row.profit : row.totalAmount)" :description="t(sales ? 'profit' : 'totalAmount') + ' · ' + row.currencyName" />
    </UPageGrid>
    <UPageGrid class="grid-cols-1 lg:grid-cols-2 gap-4 items-start">
      <ReportTable v-for="(table, i) in tables" :key="table.title" v-bind="table" :context="report" :class="[0, 5].includes(i) ? 'lg:col-span-2' : ''" />
    </UPageGrid>
  </template>
</template>
