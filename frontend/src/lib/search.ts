// Same normalization as the API: case, accents and repeated spaces do not matter when searching.
export function searchKey(value: string) {
  return value.normalize('NFD').replace(/\p{Mn}/gu, '').toLowerCase().replace(/\s+/g, ' ').trim()
}
