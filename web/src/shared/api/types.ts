// Money and quantities are strings on purpose: a JavaScript number is floating point.
// The server does all arithmetic; the browser only shows and sends values.
export type Decimal = string

export interface Actor {
  type: string
  name: string
  onBehalfOf: string | null
}
