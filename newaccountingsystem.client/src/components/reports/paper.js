import { formatCell } from './document'
import { t } from '../../locale'

const mm = 72 / 25.4
const margin = 12 * mm
const teal = '#0F766E'
const ink = '#18181B'
const muted = '#71717A'
const stripe = '#FAFAFA'

export async function loadLogo(url) {
  if (!url) return
  const image = new Image()
  image.src = url
  await image.decode()
  return image
}

// Measure in points once, then paint the exact same pages for preview, print and PDF.
export async function paginate(model, orientation) {
  const landscape = orientation === 'landscape'
  const width = (landscape ? 297 : 210) * mm
  const height = (landscape ? 210 : 297) * mm
  const inner = width - 2 * margin
  const bottom = height - margin - 22
  const rtl = model.rtl
  const family = rtl ? 'Vazirmatn' : '"Inter Variable", Vazirmatn'
  const font = (size, bold) => (bold ? 650 : 400) + ' ' + size + 'pt ' + family
  const [logo] = await Promise.all([loadLogo(model.logo), document.fonts.load(font(10)), document.fonts.load(font(10, true))])
  const measure = document.createElement('canvas').getContext('2d')
  const pages = []
  let commands, y
  const left = (x, w) => margin + (rtl ? inner - x - w : x)
  function box(x, top, w, h, color) {
    commands.push(ctx => {
      ctx.fillStyle = color
      ctx.fillRect(left(x, w), top, w, h)
    })
  }
  function text(value, x, top, w, size = 9, color = ink, bold = false) {
    const label = rtl ? formatCell(value).replace(/[0-9۰-۹]{4}-[0-9۰-۹]{2}-[0-9۰-۹]{2}/g, '\u2066$&\u2069') : formatCell(value)
    commands.push(ctx => {
      ctx.font = font(size, bold).replace('pt ', 'px ')
      ctx.direction = rtl ? 'rtl' : 'ltr'
      ctx.textAlign = 'start'
      ctx.fillStyle = color
      ctx.fillText(label, left(x, w) + (rtl ? w : 0), top + size, w)
    })
  }
  function wrap(value, w, size = 9, bold = false) {
    measure.font = font(size, bold).replace('pt ', 'px ')
    const lines = []
    for (const paragraph of formatCell(value).split(/\r?\n/)) {
      let line = ''
      for (const word of paragraph.split(/\s+/)) {
        const joined = line ? line + ' ' + word : word
        if (measure.measureText(joined).width <= w) { line = joined; continue }
        if (line) lines.push(line)
        line = ''
        for (const char of word) {
          if (measure.measureText(line + char).width > w) { lines.push(line); line = '' }
          line += char
        }
      }
      lines.push(line)
    }
    return lines
  }
  function page() {
    commands = []
    pages.push(commands)
    y = margin
    const first = pages.length === 1
    const gap = first && logo ? 49 : 0
    if (gap) {
      const scale = Math.min(40 / logo.width, 40 / logo.height)
      commands.push(ctx => ctx.drawImage(logo, left(0, 40), margin, logo.width * scale, logo.height * scale))
    }
    text(model.company, gap, y, inner * 0.56 - gap, first ? 14 : 10, ink, true)
    text(model.reference, inner * 0.58, y, inner * 0.42, 9, muted)
    y += first ? 19 : 14
    if (first) {
      text(model.contacts.join(' · '), gap, y, inner - gap, 9, muted)
      y += 23
    }
    text(model.title, 0, y, inner, first ? 20 : 11, teal, true)
    y += first ? 31 : 19
    box(0, y, inner, 1, teal)
    y += 9
  }
  function reserve(h) { if (y + h > bottom) page() }
  function paragraph(label, size = 10, bold = false) {
    for (const line of wrap(label, inner, size, bold)) {
      reserve(size + 6)
      text(line, 0, y, inner, size, bold ? teal : ink, bold)
      y += size + 6
    }
  }
  page()
  paragraph([model.generated, t('preparedBy') + ' · ' + model.user, ...model.filters].join('    |    '), 9)
  y += 6
  const across = landscape ? 4 : 3
  const card = inner / across
  for (let i = 0; i < model.metrics.length; i += across) {
    const metrics = model.metrics.slice(i, i + across)
    const h = metrics.some(m => m.detail) ? 61 : 45
    reserve(h)
    metrics.forEach((m, j) => {
      const x = card * j
      box(x, y, card - 5, h - 4, stripe)
      text(m.label, x + 6, y + 4, card - 17, 9, muted)
      text(formatCell(m.value, m.kind), x + 6, y + 18, card - 17, 13, teal, true)
      if (m.detail) text(m.detail, x + 6, y + 37, card - 17)
    })
    y += h
  }
  for (const note of model.notes || []) paragraph(note)
  for (const chart of model.charts || []) {
    const rows = chart.rows.flatMap(row => chart.categories.map(c => [row.label + ' · ' + c.label, row[c.key] ?? 0]))
    const max = rows.reduce((v, r) => Math.max(v, Math.abs(r[1])), 1)
    rows.forEach(([label, value], i) => {
      if (!i || y + 17 > bottom) { reserve(40); paragraph(chart.title, 11, true) }
      text(label, 0, y, inner * 0.42)
      box(inner * 0.44, y + 3, inner * 0.35 * Math.abs(value) / max, 7, value < 0 ? muted : teal)
      text(formatCell(value, chart.kind), inner * 0.81, y, inner * 0.19)
      y += 16
    })
    y += 6
  }
  for (const table of model.tables) {
    // Wide portrait reports continue horizontally with identifying columns repeated.
    const capacity = Math.floor(inner / 55)
    const indices = table.headers.map((_, i) => i)
    const repeat = table.keys.includes('item') && table.keys.includes('number')
      ? ['number', 'transactionType', 'item'].map(key => table.keys.indexOf(key))
      : indices.slice(0, 3)
    const bands = [indices.slice(0, capacity)]
    for (let i = capacity; i < indices.length; i += capacity - repeat.length)
      bands.push([...repeat, ...indices.slice(i, i + capacity - repeat.length)])
    for (const [band, cols] of bands.entries()) {
      const w = inner / cols.length
      const title = table.title + (bands.length > 1 ? '  (' + (band + 1) + '/' + bands.length + ')' : '')
      const labels = cols.map(i => wrap(table.headers[i], w - 7, 9, true))
      const hh = Math.max(...labels.map(lines => lines.length)) * 13 + 8
      function heading() {
        paragraph(title, 11, true)
        box(0, y, inner, hh, teal)
        labels.forEach((lines, i) => lines.forEach((l, j) => text(l, i * w + 3, y + j * 13 + 3, w - 7, 9, '#fff', true)))
        y += hh
      }
      reserve(hh + 42)
      heading()
      if (!table.rows.length) paragraph(t('empty'))
      const totals = table.totals.filter(row => cols.some(i => i > 0 && typeof row[i] === 'number'))
      for (const [index, row] of [...table.rows, ...totals].entries()) {
        const total = index >= table.rows.length
        const cells = cols.map((i, position) => {
          const value = total && position === 0 ? row[0] : row[i]
          if (typeof value === 'number') return [formatCell(value, table.kinds[i])]
          return wrap(value, w - 7, 9, total)
        })
        const length = Math.max(...cells.map(c => c.length))
        if (y + length * 13 + 7 > bottom && length * 13 + hh + 95 < bottom - margin) { page(); heading() }
        for (let start = 0; start < length;) {
          if (bottom - y < 21) { page(); heading() }
          const count = Math.min(length - start, Math.floor((bottom - y - 7) / 13))
          if (count < 1) throw new Error('Report header exceeds paper size')
          const h = count * 13 + 7
          box(0, y, inner, h, total ? '#CCFBF1' : index % 2 ? stripe : '#fff')
          cells.forEach((cell, i) => cell.slice(start, start + count).forEach((line, j) =>
            text(line, w * i + 3, y + j * 13 + 3, w - 7, 9, ink, total)))
          y += h
          box(0, y, inner, 0.45, '#E4E4E7')
          start += count
        }
      }
      y += 13
    }
  }
  reserve(62)
  model.signatures.forEach((label, i) => {
    const w = inner / 3
    box(w * i, y + 30, w - 16, 0.6, muted)
    text(label, w * i, y + 34, w - 16, 9, ink, true)
    if (!i) text(model.user, 0, y + 47, w - 16)
  })
  pages.forEach((p, i) => {
    commands = p
    box(0, bottom + 4, inner, 0.5, muted)
    text(model.generated + ' · ' + model.reference, 0, bottom + 9, inner * 0.74, 9, muted)
    text([t('reportPage'), formatCell(i + 1, 'count'), t('reportOf'), formatCell(pages.length, 'count')].join(' '), inner * 0.78, bottom + 9, inner * 0.22, 9, muted)
  })
  return { width, height, count: pages.length, async render(index) {
    const canvas = document.createElement('canvas')
    canvas.width = Math.ceil(width * 2.5)
    canvas.height = Math.ceil(height * 2.5)
    const ctx = canvas.getContext('2d')
    ctx.fillStyle = '#fff'
    ctx.fillRect(0, 0, canvas.width, canvas.height)
    ctx.scale(2.5, 2.5)
    for (const draw of pages[index]) draw(ctx)
    const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.95))
    canvas.width = 0
    return blob
  } }
}

export async function pdfFile(paper, model) {
  const { PDFDocument } = await import('pdf-lib')
  const pdf = await PDFDocument.create()
  pdf.setTitle(model.title)
  pdf.setAuthor(model.user)
  const { width, height } = paper
  for (let i = 0; i < paper.count; i++) {
    const image = await pdf.embedJpg(await (await paper.render(i)).arrayBuffer())
    pdf.addPage([width, height]).drawImage(image, { x: 0, y: 0, width, height })
  }
  return new Blob([await pdf.save()], { type: 'application/pdf' })
}
