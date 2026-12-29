<script setup>
import { onMounted, ref } from 'vue'
import { useHead } from '#imports'
import { languageCodes } from './preferences'
import { calendarDate, dateText } from './calendar'
import { localized, t } from './locale'

const props = defineProps({ data: Object, autoPrint: Boolean, hasLogo: Boolean })
defineEmits(['close', 'newSale'])
const invoice = props.data
const company = invoice.company || {}
const locale = languageCodes[invoice.settings.InvoiceLanguage] || 'en'
const label = key => localized(key, locale, 'invoice')
const digits = value => String(value).replace(/\d/g, digit => locale === 'en' ? digit : '۰۱۲۳۴۵۶۷۸۹'[digit])
const date = digits(dateText(calendarDate(invoice.date, invoice.settings.InvoiceDate === 'HJ' ? 'persian' : 'gregory')))
const paper = invoice.settings.SaleInvoicePrintPageType
const thermal = paper === 'Thermal'
const sheet = ref()
const fields = ['totalAmount', 'previousBalance', 'receivedAmount', 'remainingAmount']
const format = value => value == null ? '—' : digits(new Intl.NumberFormat('en', {
  useGrouping: false, maximumFractionDigits: 3,
}).format(value))
const rows = invoice.lines.map((line, index) => ({
  ...line, id: digits(index + 1), quantity: format(line.quantity) + ' ' + line.unit,
  unitPrice: format(line.unitPrice), totalAmount: format(line.totalAmount),
}))
const columns = ['id', 'item', 'unitPrice', 'quantity', 'totalAmount', 'remarks']
  .map(accessorKey => ({ accessorKey, header: accessorKey === 'id' ? '#' : localized(accessorKey, locale, 'invoiceLine') }))
useHead({ style: [{ key: 'sale-paper', textContent: thermal
  ? '@page { size: auto; margin: 2mm }'
  : '@page { size: ' + (paper === 'A5' ? 'A5' : 'A4') + '; margin: 9mm }' }] })
async function print() {
  await document.fonts.ready
  const images = sheet.value?.$el?.querySelectorAll('img') || []
  await Promise.all(Array.from(images, image => image.decode().catch(() => {})))
  if (sheet.value) window.print()
}
onMounted(() => { if (props.autoPrint) print() })
</script>

<template>
  <UCard ref="sheet" class="purchase-print sale-invoice min-w-0 bg-elevated" :class="{ thermal }"
    :ui="{ header: 'flex flex-wrap gap-2 print:hidden', body: 'space-y-4 print:p-0' }">
    <template #header>
      <UButton icon="i-lucide-printer" :label="t('printSale')" @click="print" />
      <UButton icon="i-lucide-plus" variant="outline" :label="t('newSale')" @click="$emit('newSale')" />
      <UButton color="neutral" variant="ghost" :label="t('close')" @click="$emit('close')" />
    </template>
    <UPageList :lang="locale" :dir="locale === 'en' ? 'ltr' : 'rtl'" class="gap-4 text-start">
      <UUser :name="company.name" :description="[company.address, company.firstPhone, company.secondPhone, company.email].filter(Boolean).join(' · ')"
        :avatar="hasLogo ? { src: '/api/panel/logo', loading: 'eager' } : undefined" size="xl" :ui="{ description: 'whitespace-normal break-words' }" />
      <UPageCard variant="naked" :title="label('number') + ' ' + digits(String(invoice.number).padStart(6, '0')) + ' · ' + date"
        :description="[label('customer'), invoice.customer, invoice.code, invoice.currency].filter(Boolean).join(' · ')" />
      <UBadge v-if="invoice.held || invoice.refunded" class="self-start" variant="subtle" :label="label(invoice.held ? 'held' : 'refunded')" />
      <UTable v-if="!thermal" :data="rows" :columns="columns" :empty="label('empty')"
        :ui="{ td: 'text-start whitespace-normal break-words p-2', th: 'text-start whitespace-normal p-2' }" />
      <UPageList v-else divide>
        <UPageCard v-for="row in rows" :key="row.id" variant="naked" class="py-2" :title="row.id + ' · ' + row.item"
          :description="row.quantity + ' × ' + row.unitPrice + ' = ' + row.totalAmount + (row.remarks ? ' · ' + row.remarks : '')" />
      </UPageList>
      <UPageCard v-if="invoice.remarks" variant="naked" :title="label('remarks')" :description="invoice.remarks" />
      <UPageGrid :class="thermal ? 'grid-cols-1 sm:grid-cols-1 lg:grid-cols-1' : 'grid-cols-2 sm:grid-cols-2 lg:grid-cols-4'" class="gap-2">
        <UPageCard v-for="key in fields" :key="key" variant="naked" :title="format(invoice[key]) + ' ' + invoice.currency" :description="label(key)" />
      </UPageGrid>
      <USeparator />
      <UPageCard variant="naked" :description="label('invoiceReturns')" />
      <UPageCard variant="naked" :title="label('invoiceStamp')" :description="label('invoiceValidity')" />
    </UPageList>
  </UCard>
</template>

<style>
.sale-invoice.thermal { max-width: 76mm; margin-inline: auto; }
@media print {
  .sale-invoice, .sale-invoice * { color: black !important; background: white !important; }
  .sale-invoice tr { break-inside: avoid; }
  .sale-invoice table { table-layout: fixed; overflow-wrap: anywhere; }
  .sale-invoice tr > :first-child { width: 8%; }
}
</style>
