const small = {
  en: 'zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen'.split(' '),
  fa: 'صفر یک دو سه چهار پنج شش هفت هشت نه ده یازده دوازده سیزده چهارده پانزده شانزده هفده هجده نوزده'.split(' '),
  ps: ['صفر','یو','دوه','درې','څلور','پنځه','شپږ','اووه','اته','نه','لس','یوولس','دولس','دیارلس','څوارلس','پنځلس','شپاړلس','اوولس','اتلس','نولس','شل','یوویشت','دوه ویشت','درویشت','څلورویشت','پنځه ویشت','شپږویشت','اوه ویشت','اته ویشت','نه ویشت'],
}
const tens = {
  en: 'zero ten twenty thirty forty fifty sixty seventy eighty ninety'.split(' '),
  fa: 'صفر ده بیست سی چهل پنجاه شصت هفتاد هشتاد نود'.split(' '),
  ps: 'صفر لس شل دیرش څلویښت پنځوس شپیته اویا اتیا نوی'.split(' '),
}
const scales = {
  en: 'hundred thousand million billion trillion quadrillion quintillion'.split(' '),
  fa: 'صد هزار میلیون میلیارد تریلیون کوادریلیون کوینتیلیون'.split(' '),
  ps: 'سل زر ملیون میلیارد بیلیون بیلیارډ تریلیون'.split(' '),
}
const plural = 'سوه زره ملیونه میلیارده بیلیونه بیلیارډه تریلیونه'.split(' ')
const hundreds = 'صفر صد دوصد سیصد چهارصد پنجصد ششصد هفتصد هشتصد نهصد'.split(' ')

function integer(n, lang) {
  if (n < small[lang].length) return small[lang][n]
  const join = lang === 'fa' ? ' و ' : ' '
  if (n < 100) {
    const parts = [tens[lang][Math.floor(n / 10)]]
    if (n % 10) parts.push(small[lang][n % 10])
    return (lang === 'ps' ? parts.reverse() : parts).join(join)
  }
  const index = Math.min(6, Math.floor(Math.log10(n) / 3))
  const divisor = index ? 1000 ** index : 100
  const count = Math.floor(n / divisor)
  const rest = n % divisor
  let label = integer(count, lang) + ' ' + scales[lang][index]
  if (lang === 'fa' && !index) label = hundreds[count]
  if (lang === 'ps') {
    if (count > 1) label = integer(count, lang) + ' ' + plural[index]
    else if (index < 2 && !rest) label = scales.ps[index]
  }
  return rest ? label + (lang === 'ps' && rest < 100 ? ' او ' : join) + integer(rest, lang) : label
}

export function amountWords(value, lang) {
  const n = Math.abs(Number(value))
  if (!Number.isFinite(n)) return ''
  const fraction = Math.round((n - Math.trunc(n)) * 100)
  const prefix = value < 0 ? (lang === 'en' ? 'minus ' : 'منفی ') : ''
  return prefix + integer(Math.trunc(n), lang) +
    (fraction ? (lang === 'en' ? ' point ' : ' اعشاریه ') + integer(fraction, lang) : '')
}
