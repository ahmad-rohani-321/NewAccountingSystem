import { numberSettings } from '../../numberFormat'
import { strToU8, zipSync } from 'fflate'
import { t } from '../../locale'
import { loadLogo } from './paper'

const ns = 'http://schemas.openxmlformats.org'
const rel = ns + '/officeDocument/2006/relationships'
const xml = value => String(value ?? '').replaceAll('&', '&amp;').replaceAll('<', '&lt;')
  .replaceAll('>', '&gt;').replaceAll('"', '&quot;').replace(/[^\t\n\r\u0020-\ud7ff\ue000-\ufffd\u{10000}-\u{10ffff}]/gu, '')
const col = i => (i >= 26 ? col(Math.floor(i / 26) - 1) : '') + String.fromCharCode(65 + i % 26)
const link = entries => '<Relationships xmlns="' + ns + '/package/2006/relationships">' +
  entries.map(([type, target], i) => `<Relationship Id="rId${i + 1}" Type="${rel}/${type}" Target="${target}"/>`).join('') + '</Relationships>'

export async function excelFile(model, orientation) {
  const files = {}
  const put = (path, text) => { files[path] = strToU8(text) }
  const logo = await loadLogo(model.logo)
  const sheetNs = ns + '/spreadsheetml/2006/main'
  const width = Math.max(5, ...model.tables.map(table => table.headers.length))
  const rows = [], merges = []
  function row(values, style = 0, merge = false, height = 21, offset = 0, kinds = []) {
    const n = rows.length + 1
    if (merge) merges.push(`<mergeCell ref="${col(offset)}${n}:${col(width - 1)}${n}"/>`)
    const cells = values.map((value, i) => {
      const numeric = typeof value === 'number' && Number.isFinite(value)
      const index = numeric ? style + (kinds[i] === 'count' ? 18 : kinds[i] === 'inventory' ? 12 : 6) : style
      const address = col(i + offset) + n
      const length = Array.from(String(value ?? '')).length
      height = Math.max(height, 16 * Math.ceil(length / (merge ? (width - offset) * 16 : 16)))
      return numeric ? `<c r="${address}" s="${index}"><v>${value}</v></c>`
        : `<c r="${address}" s="${index}" t="inlineStr"><is><t xml:space="preserve">${xml(value)}</t></is></c>`
    })
    rows.push(`<row r="${n}" ht="${Math.min(409, height)}" customHeight="1">${cells.join('')}</row>`)
  }
  row([model.company], 4, true, 32, logo ? 1 : 0)
  row([model.contacts.join(' · ')], 1, true, 26, logo ? 1 : 0)
  row([model.title], 5, true, 35)
  row([[model.reference, model.generated, model.user].join(' · ')], 1, true)
  model.filters.forEach(label => row([label], 0, true))
  for (const m of model.metrics) row([m.label, m.value, m.detail || ''], 3, false, 21, 0, [null, m.kind])
  for (const note of model.notes || []) row([note], 1, true)
  for (const chart of model.charts || []) {
    row([chart.title], 2, true)
    for (const c of chart.categories) {
      const max = chart.rows.reduce((v, r) => Math.max(v, Math.abs(r[c.key] || 0)), 1)
      for (const r of chart.rows) row([r.label, c.label, r[c.key], '▮'.repeat(Math.round(12 * Math.abs(r[c.key] || 0) / max))], 1, false, 21, 0, [null, null, chart.kind])
    }
  }
  for (const table of model.tables) {
    row([table.title], 4, true, 29)
    row(table.headers, 2)
    if (!table.rows.length) row([t('empty')], 0, true)
    table.rows.forEach((r, i) => row(r, i % 2, false, 21, 0, table.kinds))
    table.totals.forEach(r => row(r, 3, false, 21, 0, table.kinds))
  }
  row(model.signatures.flatMap(s => [s, '']).slice(0, 5), 3, false, 45)
  row([model.user], 0)
  const mime = 'application/vnd.openxmlformats-officedocument.'
  const types = { 'xl/workbook.xml': 'spreadsheetml.sheet.main', 'xl/styles.xml': 'spreadsheetml.styles',
    'xl/worksheets/sheet1.xml': 'spreadsheetml.worksheet' }
  if (logo) {
    const canvas = document.createElement('canvas')
    canvas.width = canvas.height = 180
    const scale = 180 / Math.max(logo.width, logo.height)
    canvas.getContext('2d').drawImage(logo, 0, 0, logo.width * scale, logo.height * scale)
    files['xl/media/logo.png'] = new Uint8Array(await (await new Promise(resolve => canvas.toBlob(resolve))).arrayBuffer())
    types['xl/drawings/logo.xml'] = 'drawing'
    put('xl/worksheets/_rels/sheet1.xml.rels', link([['drawing', '../drawings/logo.xml']]))
    put('xl/drawings/_rels/logo.xml.rels', link([['image', '../media/logo.png']]))
    put('xl/drawings/logo.xml', `<wsDr xmlns="${ns}/drawingml/2006/spreadsheetDrawing" xmlns:a="${ns}/drawingml/2006/main" xmlns:r="${rel}">
      <oneCellAnchor><from><col>0</col><colOff>0</colOff><row>0</row><rowOff>0</rowOff></from><ext cx="650000" cy="650000"/>
      <pic><nvPicPr><cNvPr id="1" name="Logo"/><cNvPicPr/></nvPicPr><blipFill><a:blip r:embed="rId1"/><a:stretch><a:fillRect/></a:stretch></blipFill>
      <spPr><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></spPr></pic><clientData/></oneCellAnchor></wsDr>`)
  }
  put('[Content_Types].xml', `<Types xmlns="${ns}/package/2006/content-types">
    <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
    <Default Extension="xml" ContentType="application/xml"/><Default Extension="png" ContentType="image/png"/>
    ${Object.entries(types).map(([path, type]) => `<Override PartName="/${path}" ContentType="${mime}${type}+xml"/>`).join('')}</Types>`)
  put('_rels/.rels', link([['officeDocument', 'xl/workbook.xml']]))
  put('xl/_rels/workbook.xml.rels', link([['worksheet', 'worksheets/sheet1.xml'], ['styles', 'styles.xml']]))
  put('xl/workbook.xml', `<workbook xmlns="${sheetNs}" xmlns:r="${rel}"><sheets><sheet name="${xml(model.title.replace(/[\\/?*:[\]]/g, ' ').slice(0, 31))}" sheetId="1" r:id="rId1"/></sheets></workbook>`)
  const fonts = [10, 10, 10, 14, 20].map((size, i) => `<font>${i ? '<b/>' : ''}<sz val="${size}"/><color rgb="FF${i === 1 ? 'FFFFFF' : i > 1 ? '0F766E' : '18181B'}"/><name val="${model.rtl ? 'Vazirmatn' : 'Inter'}"/></font>`)
  const formats = [numberSettings.accounting, numberSettings.inventory, 0].map((places, i) => {
    const code = (numberSettings.arabic ? '[$-3000429]' : '') + '#,##0' + (places ? '.' + '0'.repeat(places) : '')
    return `<numFmt numFmtId="${164 + i}" formatCode="${code}"/>`
  })
  const styles = Array.from({ length: 24 }, (_, i) => {
    const base = i % 6
    return `<xf fontId="${[0, 0, 1, 2, 3, 4][base]}" fillId="${[0, 2, 3, 4, 0, 0][base]}" borderId="0" xfId="0" numFmtId="${i >= 6 ? 163 + Math.floor(i / 6) : 0}" applyNumberFormat="1" applyFill="1" applyFont="1" applyAlignment="1"><alignment wrapText="1" vertical="center" readingOrder="${model.rtl ? 2 : 1}"/></xf>`
  })
  put('xl/styles.xml', `<styleSheet xmlns="${sheetNs}"><numFmts count="3">${formats.join('')}</numFmts>
    <fonts count="5">${fonts.join('')}</fonts><fills count="5"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill>
    ${['FAFAFA', '0F766E', 'CCFBF1'].map(c => `<fill><patternFill patternType="solid"><fgColor rgb="FF${c}"/><bgColor indexed="64"/></patternFill></fill>`).join('')}
    </fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
    <cellXfs count="24">${styles.join('')}</cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>`)
  const m = 12 / 25.4
  put('xl/worksheets/sheet1.xml', `<worksheet xmlns="${sheetNs}" xmlns:r="${rel}">
    <sheetPr><pageSetUpPr fitToPage="1"/></sheetPr><sheetViews><sheetView workbookViewId="0" rightToLeft="${Number(model.rtl)}" showGridLines="0"/></sheetViews>
    <cols><col min="1" max="${width}" width="23" customWidth="1"/></cols><sheetData>${rows.join('')}</sheetData>
    <mergeCells count="${merges.length}">${merges.join('')}</mergeCells>
    <pageMargins left="${m}" right="${m}" top="${m}" bottom="${m}" header="0.2" footer="0.2"/>
    <pageSetup orientation="${orientation}" paperSize="9" fitToWidth="1" fitToHeight="0"/>
    <headerFooter><oddFooter>&amp;L${xml(model.generated)} &amp;R${t('reportPage')} &amp;P ${t('reportOf')} &amp;N</oddFooter></headerFooter>
    ${logo ? '<drawing r:id="rId1"/>' : ''}</worksheet>`)
  return new Blob([zipSync(files)], { type: mime + 'spreadsheetml.sheet' })
}
