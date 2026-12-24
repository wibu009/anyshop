/**
 * The lunar calendar as it is used in Vietnam, calculated from the moon and the sun (the method of Hồ Ngọc Đức, after
 * Jean Meeus). The calendar of the browser is the Chinese one: it is wrong by a day when the new moon is close to
 * midnight, such as at the new year of 2027, and one hour of difference makes other dates in years such as 2030.
 */
const timeZone = 7 / 24
const month = 29.530588853
const first = 2415021.076998695

const sin = (degrees: number) => Math.sin((degrees * Math.PI) / 180)

/** The day with new moon number k since 1900, as a Julian day. */
function newMoon(k: number) {
  const t = k / 1236.85
  const [t2, t3] = [t * t, t * t * t]
  const mean = 2415020.75933 + 29.53058868 * k + 0.0001178 * t2 - 0.000000155 * t3 + 0.00033 * sin(166.56 + 132.87 * t - 0.009173 * t2)
  const sun = 359.2242 + 29.10535608 * k - 0.0000333 * t2 - 0.00000347 * t3
  const moon = 306.0253 + 385.81691806 * k + 0.0107306 * t2 + 0.00001236 * t3
  const node = 21.2964 + 390.67050646 * k - 0.0016528 * t2 - 0.00000239 * t3
  const correction =
    (0.1734 - 0.000393 * t) * sin(sun) + 0.0021 * sin(2 * sun) - 0.4068 * sin(moon) + 0.0161 * sin(2 * moon) - 0.0004 * sin(3 * moon) + 0.0104 * sin(2 * node) -
    0.0051 * sin(sun + moon) - 0.0074 * sin(sun - moon) + 0.0004 * sin(2 * node + sun) - 0.0004 * sin(2 * node - sun) - 0.0006 * sin(2 * node + moon) + 0.001 * sin(2 * node - moon) + 0.0005 * sin(2 * moon + sun)
  const clock = -0.000278 + 0.000265 * t + 0.000262 * t2
  return Math.floor(mean + correction - clock + 0.5 + timeZone)
}

/** In which twelfth of its way around the sky the sun is at the start of a day. */
function sunPart(day: number) {
  const t = (day - 0.5 - timeZone - 2451545) / 36525
  const mean = 357.5291 + 35999.0503 * t - 0.0001559 * t * t - 0.00000048 * t ** 3
  const longitude =
    280.46645 + 36000.76983 * t + 0.0003032 * t * t + (1.9146 - 0.004817 * t - 0.000014 * t * t) * sin(mean) + (0.019993 - 0.000101 * t) * sin(2 * mean) + 0.00029 * sin(3 * mean)
  return Math.floor((((longitude % 360) + 360) % 360) / 30)
}

const julianDay = (year: number, monthIndex: number, day: number) => Math.floor(Date.UTC(year, monthIndex, day) / 86_400_000) + 2440588

/** The first day of the eleventh month, which always has the winter solstice in it. */
function eleventhMonth(year: number) {
  const k = Math.floor((julianDay(year, 11, 31) - 2415021) / month)
  const start = newMoon(k)
  return sunPart(start) >= 9 ? newMoon(k - 1) : start
}

/** Which month after the eleventh one is the extra one: the first in which the sun does not reach a new part. */
function extraMonth(start: number) {
  const k = Math.floor((start - first) / month + 0.5)
  let last = -1
  for (let i = 1; i < 14; i++) {
    const part = sunPart(newMoon(k + i))
    if (part === last) return i - 1
    last = part
  }
  return 13
}

/** The day in our calendar on which the first ten months of a lunar year have this date. */
export function lunarDate(year: number, lunarMonth: number, day: number) {
  const [start, next] = [eleventhMonth(year - 1), eleventhMonth(year)]
  let offset = lunarMonth + 1
  if (next - start > 365 && offset >= extraMonth(start)) offset++
  const julian = newMoon(Math.floor((start - first) / month + 0.5) + offset) + day - 1
  const date = new Date((julian - 2440588) * 86_400_000)
  return new Date(date.getUTCFullYear(), date.getUTCMonth(), date.getUTCDate())
}
