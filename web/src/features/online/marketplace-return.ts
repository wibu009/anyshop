/** What a marketplace writes into the address when it sends the owner back. Shopee keeps our own part, and TikTok gives it back as "state". */
export interface MarketplaceReturn {
  id: string
  code: string
  shopNumber?: string
}

const isId = (text: string | null): text is string => /^[0-9a-f]{8}-[0-9a-f-]{27}$/i.test(text ?? '')

function read(): MarketplaceReturn | undefined {
  const query = new URLSearchParams(window.location.search)
  const [id, code] = [query.get('marketplace') ?? query.get('state'), query.get('code')]
  if (!isId(id) || !code) return undefined
  return { id, code, ...(query.get('shop_id') && { shopNumber: query.get('shop_id')! }) }
}

/** Read once, because the code leaves the address at once: it must not stay in the history or in a copied link. */
export const marketplaceReturn = read()
if (marketplaceReturn) window.history.replaceState(null, '', `${window.location.pathname}#/marketplaces`)
