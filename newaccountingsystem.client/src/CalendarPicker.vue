<script setup>
import { computed } from 'vue'
import { today } from '@internationalized/date'
import { calendarDate, formatDate, locales, timeZone } from './calendar'
import { calendar, language, languages } from './preferences'

const iso = defineModel({ type: String, default: () => today(timeZone).toString() })
const selected = computed({
  get: () => calendarDate(iso.value, calendar.value),
  set: date => { if (date) iso.value = date.toString() },
})
const labels = {
  en: ['Calendar', 'Gregorian', 'Afghan Jalali', 'Language'],
  ps: ['کلیزه', 'میلادي', 'لمریزه هجري', 'ژبه'],
  fa: ['تقویم', 'میلادی', 'هجری شمسی افغانستان', 'زبان'],
}
const t = computed(() => labels[language.value])
const options = computed(() => [
  { value: 'gregory', label: t.value[1] },
  { value: 'persian', label: t.value[2] },
])
</script>

<template>
  <UPopover :content="{ align: 'start' }">
    <UButton icon="i-lucide-calendar-days" variant="outline" color="neutral"
      :label="formatDate(selected, language)" :title="t[0]" />
    <template #content>
      <UContainer class="space-y-3 p-3 sm:px-3 lg:px-3" :dir="language === 'en' ? 'ltr' : 'rtl'">
        <USelect v-model="language" :items="languages" :aria-label="t[3]" icon="i-lucide-languages" class="w-full" />
        <USelect v-model="calendar" :items="options" :aria-label="t[0]" class="w-full" />
        <UCalendar :key="calendar + language" v-model="selected" :week-starts-on="6"
          :locale="locales[language] + '-u-ca-' + calendar" :prevent-deselect="true">
          <template #heading="{ date }">{{ formatDate(date, language, false) }}</template>
        </UCalendar>
      </UContainer>
    </template>
  </UPopover>
</template>

