/** The values that a person typed or scanned, one per line or separated by commas. */
export const splitValues = (text: string) =>
  text
    .split(/[\n,]/)
    .map((value) => value.trim())
    .filter(Boolean)
