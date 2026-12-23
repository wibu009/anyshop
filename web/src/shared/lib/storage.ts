/** The storage of a browser can be full or switched off. The page then works as long as it stays open. */
export function readStored<T>(storage: () => Storage, key: string): T | undefined {
  try {
    return (JSON.parse(storage().getItem(key) ?? 'null') as T | null) ?? undefined
  } catch {
    return undefined
  }
}

/** Without a value, the entry is removed. */
export function store(storage: () => Storage, key: string, value: unknown) {
  try {
    if (value === undefined) storage().removeItem(key)
    else storage().setItem(key, JSON.stringify(value))
  } catch {
    // See above.
  }
}

// Even reading the property can fail, so it is only read inside the functions above.
export const local = () => localStorage
export const session = () => sessionStorage
