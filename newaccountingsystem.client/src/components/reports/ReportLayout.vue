<script setup>
import { ref, shallowRef, onUnmounted } from 'vue'
import '@fontsource-variable/inter'
import { t } from '../../locale'
import ReportActions from './ReportActions.vue'
import ReportHeader from './ReportHeader.vue'
import ReportSummary from './ReportSummary.vue'
import ReportChart from './ReportChart.vue'
import ReportTable from './ReportTable.vue'
import ReportSignatures from './ReportSignatures.vue'
import ReportFooter from './ReportFooter.vue'
import { paginate, pdfFile } from './paper'

const props = defineProps({ model: { type: Object, required: true } })
const orientation = ref(props.model.variant === 'inventory' ? 'landscape' : 'portrait')
const busy = ref('')
const error = ref(false)
const preview = ref(false)
const pages = shallowRef([])
let disposed = false
function clear() {
  pages.value.forEach(url => URL.revokeObjectURL(url))
  pages.value = []
}
onUnmounted(() => { disposed = true; clear() })

function download(blob, extension) {
  const link = document.createElement('a')
  link.href = URL.createObjectURL(blob)
  link.download = props.model.reference + '.' + extension
  link.click()
  setTimeout(() => URL.revokeObjectURL(link.href), 60000)
}
async function printPages() {
  const frame = document.createElement('iframe')
  frame.style.cssText = 'position:fixed;width:1px;height:1px;opacity:0;pointer-events:none'
  document.body.append(frame)
  try {
    const doc = frame.contentDocument
    const css = doc.createElement('style')
    css.textContent = '@page{size:A4 ' + orientation.value + ';margin:0} body{margin:0}img{display:block;width:100%;height:100vh;break-after:page}img:last-child{break-after:auto}'
    doc.head.append(css)
    doc.title = props.model.reference
    await Promise.all(pages.value.map(async src => {
      const image = doc.createElement('img')
      image.src = src
      doc.body.append(image)
      await image.decode()
    }))
    frame.contentWindow.addEventListener('afterprint', () => frame.remove(), { once: true })
    frame.contentWindow.print()
  } finally { setTimeout(() => frame.remove(), 120000) }
}
async function run(action) {
  if (busy.value) return
  busy.value = action
  error.value = false
  try {
    if (action === 'excel') {
      const { excelFile } = await import('./excel')
      const blob = await excelFile(props.model, orientation.value)
      if (!disposed) download(blob, 'xlsx')
      return
    }
    const paper = await paginate(props.model, orientation.value)
    if (action === 'pdf') {
      const blob = await pdfFile(paper, props.model)
      if (!disposed) download(blob, 'pdf')
      return
    }
    clear()
    for (let i = 0; i < paper.count; i++) {
      const image = await paper.render(i)
      if (disposed) return
      pages.value.push(URL.createObjectURL(image))
    }
    if (action === 'preview') preview.value = true
    else await printPages()
  } catch { error.value = true }
  finally {
    if (!preview.value) clear()
    busy.value = ''
  }
}
</script>

<template>
  <UPageList class="report-document min-w-0 gap-4" :dir="model.rtl ? 'rtl' : 'ltr'" :lang="model.language" :data-layout="model.variant" :data-orientation="orientation">
    <ReportActions v-model="orientation" :busy="busy" @run="run" />
    <UAlert v-if="error" color="error" :title="t('error')" />
    <ReportHeader :model="model" />
    <ReportSummary :metrics="model.metrics" />
    <UAlert v-for="(note, index) in model.notes" :key="index" color="neutral" variant="subtle" :title="note" />
    <ReportChart v-for="chart in model.charts" :key="chart.title" v-bind="chart" />
    <ReportTable v-for="(table, index) in model.tables" :key="index" :table="table" />
    <ReportSignatures :model="model" />
    <ReportFooter :model="model" />
    <UModal v-model:open="preview" :title="model.title" :description="model.reference"
      :ui="{ content: 'sm:max-w-6xl', body: 'bg-muted space-y-5' }" @after:leave="clear">
      <template #body>
        <UPageList v-for="(src, i) in pages" :key="src" class="mx-auto max-w-full" :style="{ width: orientation === 'portrait' ? '210mm' : '297mm' }">
          <img :src="src" :alt="model.title + ' ' + (i + 1)" class="w-full shadow-sm">
          <ReportFooter :model="model" :page="i + 1" :count="pages.length" />
        </UPageList>
      </template>
      <template #footer>
        <UButton icon="i-lucide-printer" :label="t('reportPrint')" @click="printPages" />
        <UButton icon="i-lucide-file-text" :label="t('reportPdf')" :loading="busy === 'pdf'" variant="outline" @click="run('pdf')" />
      </template>
    </UModal>
  </UPageList>
</template>

<style>
.report-document { font-family: Vazirmatn, sans-serif; }
.report-document[lang=en] { font-family: 'Inter Variable', Vazirmatn, sans-serif; }
html:not(.dark) .report-document {
  --ui-primary: #0F766E; --ui-text: #18181B; --ui-text-muted: #71717A;
  --ui-border: #E4E4E7; --ui-bg-muted: #FAFAFA;
}
.report-document[data-layout=inventory] td { font-size: 9pt; }
@media print {
  @page report { size: A4 portrait; margin: 12mm; @bottom-center { content: counter(page) " / " counter(pages); } }
  @page inventory { size: A4 landscape; margin: 12mm; @bottom-center { content: counter(page) " / " counter(pages); } }
  body:has(.report-document) *:not(:has(.report-document), .report-document, .report-document *) { display: none !important; }
  body:has(.report-document) *:has(.report-document) { display:block!important; position:static!important; height:auto!important; overflow:visible!important; padding:0!important; }
  .report-document { page: report; display:block!important; }
  .report-document[data-orientation=landscape] { page: inventory; }
  .report-document, .report-document * { background:white!important; color:#18181B!important; overflow:visible!important; }
  .report-document table { table-layout:fixed; width:100%; }
  .report-document td, .report-document th { overflow-wrap:anywhere; padding:2pt; font-size:9pt; }
  .report-document thead { display:table-header-group; }
  .report-document svg { max-width:100%; }
  .report-document tr { break-inside:avoid; }
}
</style>
