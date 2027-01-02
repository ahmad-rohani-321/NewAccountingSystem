<script setup>
import { nextTick, onMounted, onUnmounted, ref } from 'vue'
import { now, toCalendarDate } from '@internationalized/date'
import { digits, money as format, quantity } from './numberFormat'
import { useHead } from '#imports'
import { languageCodes } from './preferences'
import { calendarDate, dateText, timeZone } from './calendar'
import { localized, t } from './locale'

const props = defineProps({ data: Object, autoPrint: Boolean, hasLogo: Boolean })
defineEmits(['close', 'newSale'])
const invoice = props.data
const company = invoice.company || {}
const locale = languageCodes[invoice.settings.InvoiceLanguage] || 'en'
const label = key => localized(key, locale, 'invoice')
const calendar = invoice.settings.InvoiceDate === 'HJ' ? 'persian' : 'gregory'
const date = digits(dateText(calendarDate(invoice.date, calendar)))
function printTimestamp() {
  const current = now(timeZone)
  const day = dateText(calendarDate(toCalendarDate(current).toString(), calendar)).replaceAll('-', '/')
  const time = [current.hour, current.minute].map(value => String(value).padStart(2, '0')).join(':')
  return { date: digits(day), time: digits(time) }
}
const printedAt = ref(printTimestamp())
function updateTimestamp() {
  printedAt.value = printTimestamp()
}
const paper = invoice.settings.SaleInvoicePrintPageType
const thermal = paper === 'Thermal'
const size = ref(paper === 'A5' ? 'A5' : 'A4')
const sheet = ref()
const serial = digits(String(invoice.number).padStart(6, '0'))
const currency = [invoice.currency, invoice.currencySymbol && invoice.currencySymbol !== invoice.currency
  ? '(' + invoice.currencySymbol + ')' : ''].filter(Boolean).join(' ')
const status = label(invoice.refunded ? 'refunded' : invoice.held ? 'held' : 'billRegular')
const panels = [
  { title: 'billCustomer', values: [['customer', invoice.customer], ['billCode', invoice.code], ['billType', status]] },
  { title: 'billSale', values: [['number', serial], ['date', date.replaceAll('-', '/')], ['currency', currency]] },
]
const contacts = [
  ['address', company.address], ['billPhone', [company.firstPhone, company.secondPhone].filter(Boolean).join(' · ')],
  ['email', company.email],
].filter(([, value]) => value)
const fields = ['totalAmount', 'previousBalance', 'receivedAmount', 'remainingAmount']
const rows = invoice.lines.map((line, index) => ({
  ...line, id: digits(index + 1), quantity: quantity(line.quantity) + ' ' + line.unit,
  unitPrice: format(line.unitPrice), totalAmount: format(line.totalAmount),
}))
const columns = ['id', 'item', 'unitPrice', 'quantity', 'totalAmount', 'remarks']
  .map(accessorKey => ({ accessorKey, header: localized(accessorKey, locale, 'invoiceLine') }))
useHead(() => ({ style: [{ key: 'sale-paper', textContent: thermal
  ? '@page { size: auto; margin: 2mm }'
  : '@page { size: ' + size.value + ' portrait; margin: 7mm 0 } @page :first { margin: 0 }' }] }))
async function print() {
  await nextTick()
  await document.fonts.ready
  const images = sheet.value?.$el?.querySelectorAll('img') || []
  await Promise.all(Array.from(images, image => image.decode().catch(() => {})))
  updateTimestamp()
  await nextTick()
  if (sheet.value) window.print()
}
onMounted(() => {
  window.addEventListener('beforeprint', updateTimestamp)
  if (props.autoPrint) print()
})
onUnmounted(() => window.removeEventListener('beforeprint', updateTimestamp))
</script>

<template>
  <UCard ref="sheet" class="purchase-print sale-invoice min-w-0 bg-elevated" :class="{ thermal, 'paper-bill': !thermal }"
    :ui="{ header: 'flex flex-wrap gap-2 print:hidden', body: 'space-y-4 print:p-0' }">
    <template #header>
      <USelect v-if="!thermal" v-model="size" :items="['A4', 'A5']" :aria-label="t('billPaper')" />
      <UButton icon="i-lucide-printer" :label="t('printSale')" @click="print" />
      <UButton icon="i-lucide-plus" variant="outline" :label="t('newSale')" @click="$emit('newSale')" />
      <UButton color="neutral" variant="ghost" :label="t('close')" @click="$emit('close')" />
    </template>
    <UPageList v-if="!thermal" :lang="locale" :dir="locale === 'en' ? 'ltr' : 'rtl'" class="bill" :data-paper="size">
      <UPageList class="bill-main">
        <UPageGrid class="bill-brand">
          <UUser :name="company.name" :description="company.address" :avatar="{ src: hasLogo ? '/api/panel/logo' : undefined,
            alt: company.name, loading: 'eager' }" :ui="{ root: 'bill-user', avatar: 'bill-mark', name: 'bill-company', description: 'bill-muted' }" />
          <UPageList class="text-end">
            <h1>{{ label('billTitle') }}</h1>
            <span class="bill-muted">{{ label('billSubtitle') }}</span>
          </UPageList>
        </UPageGrid>
        <UBadge v-if="invoice.held || invoice.refunded" class="self-start mt-2" color="warning" :label="status" />
        <UPageGrid class="bill-panels">
          <UPageList v-for="panel in panels" :key="panel.title" class="bill-panel">
            <strong>{{ label(panel.title) }}</strong>
            <dl v-for="[key, value] in panel.values" :key="key">
              <dt>{{ label(key).replace(/:$/, '') }}:</dt>
              <dd><bdi>{{ value || '—' }}</bdi></dd>
            </dl>
          </UPageList>
        </UPageGrid>
        <UPageGrid class="bill-items">
          <h2>{{ label('billItems') }}</h2>
          <span class="bill-muted">{{ label('billCount') }}: {{ digits(rows.length) }}</span>
        </UPageGrid>
        <UTable :data="rows" :columns="columns" :empty="label('empty')" class="bill-lines">
          <template #item-cell="{ row }">
            <strong>{{ row.original.item }}</strong>
            <small v-if="row.original.aliasName && row.original.aliasName !== row.original.item">{{ row.original.aliasName }}</small>
          </template>
        </UTable>
        <UPageGrid class="bill-summary">
          <UPageList v-if="invoice.remarks?.trim()" class="bill-note">
            <strong>{{ label('billNotes') }}</strong>
            <span dir="auto">{{ invoice.remarks }}</span>
          </UPageList>
          <UPageList class="bill-totals">
            <dl v-for="key in fields" :key="key" :class="key">
              <dt>{{ label(key) }}</dt>
              <dd dir="ltr">{{ format(invoice[key]) }}</dd>
            </dl>
            <small>{{ label('currency') }} · {{ currency }}</small>
          </UPageList>
        </UPageGrid>
        <UPageGrid class="bill-signatures">
          <span>{{ label('billSellerSign') }}</span>
          <span>{{ label('billCustomerSign') }}</span>
        </UPageGrid>
      </UPageList>
      <UPageGrid class="bill-footer">
        <UPageList>
          <span v-for="[key, value] in contacts" :key="key"><b>{{ label(key) }}:</b> <bdi>{{ value }}</bdi></span>
        </UPageList>
        <UPageList class="text-end">
          <span>{{ label('invoiceValidity') }}</span>
          <span>
            {{ label('billPrintDate') }}: <bdi dir="ltr">{{ printedAt.date }}</bdi>
            &middot; {{ label('billPrintTime') }}: <bdi dir="ltr">{{ printedAt.time }}</bdi>
          </span>
        </UPageList>
      </UPageGrid>
    </UPageList>
    <UPageList v-else :lang="locale" :dir="locale === 'en' ? 'ltr' : 'rtl'" class="gap-4 text-start">
      <UUser :name="company.name" :description="[company.address, company.firstPhone, company.secondPhone, company.email].filter(Boolean).join(' · ')"
        :avatar="hasLogo ? { src: '/api/panel/logo', loading: 'eager' } : undefined" size="xl" :ui="{ description: 'whitespace-normal break-words' }" />
      <UPageCard variant="naked" :title="label('number') + ' ' + digits(String(invoice.number).padStart(6, '0')) + ' · ' + date"
        :description="[label('customer'), invoice.customer, invoice.code, invoice.currency].filter(Boolean).join(' · ')" />
      <UBadge v-if="invoice.held || invoice.refunded" class="self-start" variant="subtle" :label="label(invoice.held ? 'held' : 'refunded')" />
      <UPageList divide>
        <UPageCard v-for="row in rows" :key="row.id" variant="naked" class="py-2" :title="row.id + ' · ' + row.item"
          :description="row.quantity + ' × ' + row.unitPrice + ' = ' + row.totalAmount + (row.remarks ? ' · ' + row.remarks : '')" />
      </UPageList>
      <UPageCard v-if="invoice.remarks" variant="naked" :title="label('remarks')" :description="invoice.remarks" />
      <UPageGrid class="grid-cols-1 sm:grid-cols-1 lg:grid-cols-1 gap-2">
        <UPageCard v-for="key in fields" :key="key" variant="naked" :title="format(invoice[key]) + ' ' + invoice.currency" :description="label(key)" />
      </UPageGrid>
      <USeparator />
      <UPageCard variant="naked" :description="label('invoiceReturns')" />
      <UPageCard variant="naked" :title="label('invoiceStamp')" :description="label('invoiceValidity')" />
      <span>
        {{ label('billPrintDate') }}: <bdi dir="ltr">{{ printedAt.date }}</bdi>
        &middot; {{ label('billPrintTime') }}: <bdi dir="ltr">{{ printedAt.time }}</bdi>
      </span>
    </UPageList>
  </UCard>
</template>

<style>
.sale-invoice.thermal { max-width: 76mm; margin-inline: auto; }
.paper-bill > [data-slot="body"] { overflow-x: auto; }
.bill {
  --pine: #083d39;
  --teal: #06675e;
  --line: #d6e5e1;
  --fog: #f5faf9;
  --muted: #637d78;
  --pad: 10mm;
  --sheet: 210mm;
  --height: 296mm;
  color: #162e2c;
  background: white;
  margin-inline: auto;
  width: var(--sheet);
  min-height: var(--height);
  font: 10pt/1.5 Vazirmatn, sans-serif;
  text-align: start;
  overflow-wrap: anywhere;
  font-variant-numeric: tabular-nums;
  color-scheme: light;
}
.bill[data-paper="A5"] {
  --pad: 7mm;
  --sheet: 148mm;
  --height: 209mm;
  font-size: 8pt;
}
.bill .bill-main { display: block; padding: 0 var(--pad); }
.bill .bill-main::before {
  content: ""; display: block; height: .8em; margin-inline: calc(-1 * var(--pad));
  background: linear-gradient(to right, #c79d55 28%, #106257 28%, var(--pine));
}
.bill :is(.bill-brand,.bill-items,.bill-footer,.bill-signatures,.bill-panels,.bill-summary) {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto;
  gap: 1.2em;
  align-items: center;
}
.bill .bill-brand { padding: 1.2em 0; border-bottom: 1px solid var(--line); }
.bill .bill-user { gap: 1.1em; }
.bill .bill-mark { width: 4.7em; height: 4.7em; font-size: 1em; background: var(--fog); border: 2px solid var(--teal); border-radius: 1.1em; color: var(--teal); }
.bill .bill-mark img { object-fit: contain; }
.bill .bill-company { color: var(--pine); font-size: 1.72em; font-weight: 850; line-height: 1.45; white-space: normal; }
.bill .bill-muted,.bill small { display: block; font-size: .88em; color: var(--muted); white-space: normal; }
.bill .bill-panels { margin-top: 1em; }
.bill h1,.bill h2 { color: var(--pine); font-weight: 900; line-height: 1.35; }
.bill h1 { font-size: 2.45em; }
.bill h2 { font-size: 1.25em; }
.bill .bill-panels { grid-template-columns: 1.22fr 1fr; align-items: stretch; }
.bill .bill-panel { background: var(--fog); border: 1px solid var(--line); border-radius: 1em; padding: 1em 1.25em; gap: .85em; }
.bill .bill-panel strong,.bill .bill-note strong { color: var(--teal); font-weight: 800; }
.bill dl { display: grid; grid-template-columns: 38% 1fr; align-items: center; gap: .6em; }
.bill dt { color: var(--muted); font-size: .9em; }
.bill dd { font-weight: 700; margin: 0; }
.bill .bill-items { padding: 1.5em 0 1em; break-after: avoid; }
.bill .bill-lines { overflow: visible; }
.bill .bill-lines table { width: 100%; table-layout: fixed; border-spacing: 0; border-collapse: separate; font-size: 1em; }
.bill .bill-lines :is(td,th) {
  font-size: .95em; line-height: 1.5; padding: .62em .48em;
  white-space: normal; overflow-wrap: anywhere; text-align: start; color: inherit;
  border: none; border-bottom: 1px solid var(--line);
}
.bill .bill-lines th { color: white; background: var(--pine); font-weight: 750; }
.bill .bill-lines th:first-child { border-start-start-radius: .85em; }
.bill .bill-lines th:last-child { border-start-end-radius: .85em; }
.bill .bill-lines tr > :first-child { width: 7%; text-align: center; }
.bill .bill-lines tr > :nth-child(2) { width: 29%; color: var(--pine); }
.bill .bill-lines tr > th:nth-child(2) { color: white; }
.bill .bill-lines tr > :nth-child(4) { width: 13%; }
.bill .bill-lines tr > :nth-child(5) { font-weight: bold; }
.bill .bill-lines tr > :last-child { width: 21%; }
.bill .bill-lines tr:nth-child(even) td { background: var(--fog); }
.bill .bill-lines tbody td:last-child { color: var(--muted); font-size: .88em; }
.bill .bill-lines thead::after { display: none; }
.bill .bill-summary { grid-template-columns: 1.1fr 1fr; gap: 2em; align-items: start; margin-top: 1.3em; }
.bill .bill-note { border-inline-start: .3em solid var(--teal); padding: 1.1em; background: var(--fog); border-radius: .65em; gap: .9em; white-space: pre-line; font-size: .9em; }
.bill .bill-totals { grid-column: 2; border: 1px solid var(--line); border-radius: .95em; overflow: hidden; }
.bill .bill-totals dl { grid-template-columns: 1fr 45%; padding: .74em 1.1em; border-bottom: 1px solid var(--line); }
.bill .bill-totals dd { text-align: right; }
.bill[dir=rtl] .bill-totals dd { text-align: left; }
.bill .bill-totals .receivedAmount { background: #eff9f6; color: var(--teal); }
.bill .bill-totals .remainingAmount { background: var(--pine); color: white; font-size: 1.2em; }
.bill .remainingAmount dt { font-size: 1em; color: white; font-weight: bold; }
.bill .bill-totals small { padding: .55em 1.2em; }
.bill .bill-signatures { grid-template-columns: 1fr 1fr; text-align: center; gap: 4em; color: var(--muted); font-size: .9em; padding: 2em 0; }
.bill .bill-signatures span { border-top: 1px dashed #83a59e; padding-top: 1.2em; }
.bill .bill-footer { margin-top: auto; padding: 1.5em var(--pad); background: var(--pine); color: white; font-size: .83em; grid-template-columns: 1fr 1fr; line-height: 1.85; }
.bill :is(.bill-brand,.bill-panels,tr,.bill-summary,.bill-signatures,.bill-footer) { break-inside: avoid; }
.bill[data-paper="A5"] .bill-brand { padding: .75em 0; }
.bill[data-paper="A5"] .bill-mark { width: 3.8em; height: 3.8em; }
.bill[data-paper="A5"] .bill-panel { gap: .45em; padding: .75em; }
.bill[data-paper="A5"] .bill-items { padding: .9em 0 .55em; }
.bill[data-paper="A5"] .bill-lines :is(th,td) { padding: .4em .32em; }
.bill[data-paper="A5"] .bill-summary { margin-top: .9em; gap: 1em; }
.bill[data-paper="A5"] .bill-totals dl { padding: .5em .75em; }
.bill[data-paper="A5"] .bill-note { gap: .5em; padding: .8em; }
.bill[data-paper="A5"] .bill-footer { padding-block: .9em; }
@media screen {
  .bill { box-shadow: 0 1px 12px #0002; }
}
@media print {
  .sale-invoice.thermal, .sale-invoice.thermal * { color: black !important; background: white !important; }
  body:has(.paper-bill), body:has(.paper-bill) *:has(.paper-bill) { background: white !important; margin: 0 !important; min-height: 0 !important; }
  .sale-invoice.paper-bill { background: white; border: 0; border-radius: 0; overflow: visible; }
  .sale-invoice.paper-bill > [data-slot="body"] { padding: 0; overflow: visible; }
  .bill { print-color-adjust: exact; -webkit-print-color-adjust: exact; width: 100%; }
  .bill .bill-lines thead { display: table-header-group; }
  .bill .bill-lines { overflow: visible; }
}
</style>
