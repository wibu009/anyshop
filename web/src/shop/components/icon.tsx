/** Simple signs, drawn with one line. */
const paths: Record<string, string> = {
  check: 'M4 12.5 9.5 18 20 6.5',
  truck: 'M2 6h12v11H2zM14 10h4l4 4v3h-8M6.5 17a2 2 0 1 0 0 4 2 2 0 0 0 0-4M17.5 17a2 2 0 1 0 0 4 2 2 0 0 0 0-4',
  heart: 'M12 20S3.5 14.8 3.5 8.8A4.6 4.6 0 0 1 12 6.4a4.6 4.6 0 0 1 8.5 2.4C20.500 14.800 12 20 12 20Z',
  star: 'm12 3 2.700 5.800 6.300.800-4.600 4.300 1.200 6.300L12 17.100 6.400 20.200l1.200-6.300L3 9.600l6.300-.800z',
  shield: 'M12 3 4.500 6v6c0 4.500 3.200 7.800 7.500 9 4.300-1.200 7.500-4.500 7.500-9V6zM8.500 12l2.500 2.500 4.500-4.700',
  return: 'M4 9h11a5 5 0 0 1 0 10H8M4 9l4-4M4 9l4 4',
  phone: 'M6 3h4l1.500 5-2.500 1.500a12 12 0 0 0 5.500 5.500l1.500-2.500 5 1.500v4a2 2 0 0 1-2 2A17 17 0 0 1 4 5a2 2 0 0 1 2-2',
  clock: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18M12 7v5l3.500 2',
  gift: 'M3.500 11h17v10h-17zM2.500 7h19v4h-19zM12 7v14M12 7S7 7 7 4.500 11 3 12 7c1-4 5-5 5-2.500S12 7 12 7',
  leaf: 'M5 19C3 9 10 4 20 4c0 10-5 17-15 15M5 19c2-5 5-8 9-10',
  tool: 'M14.500 6.500a4.500 4.500 0 0 0-6 5.700L3 17.700 6.300 21l5.500-5.500a4.500 4.500 0 0 0 5.700-6L14.500 12.500 11.500 9.500z',
  cart: 'M3 4h2.500l2.200 11h10.600L20.500 7H6.500M9 19.500a1 1 0 1 0 0 2 1 1 0 0 0 0-2M17 19.500a1 1 0 1 0 0 2 1 1 0 0 0 0-2',
  search: 'M10.500 4a6.500 6.500 0 1 0 0 13 6.500 6.500 0 0 0 0-13M15.500 15.500 21 21',
  menu: 'M4 7h16M4 12h16M4 17h16',
  close: 'M6 6l12 12M18 6 6 18',
  plus: 'M12 5v14M5 12h14',
  play: 'M8 5v14l11-7z',
}

export function Icon({ name }: { name: string }) {
  return (
    <svg className="icon" viewBox="0 0 24 24" aria-hidden="true" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round">
      <path d={paths[name] ?? paths.check} />
    </svg>
  )
}
