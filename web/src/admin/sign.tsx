/** The signs of the admin area, drawn with one line. */
const paths: Record<string, string> = {
  home: 'M4 11.500 12 4l8 7.500V20h-5.500v-5h-5v5H4z',
  counter: 'M4 8h16l-1.200 5H5.200zM6 13v7h12v-7M9 8V4h6v4M10 16.500h4',
  online: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18M3.500 9.500h17M3.500 14.500h17M12 3c-5 5.500-5 12.500 0 18 5-5.500 5-12.500 0-18',
  goods: 'M12 3 4 7v10l8 4 8-4V7zM4 7l8 4 8-4M12 11v10M8 5l8 4',
  shop: 'M4 5h16v14H4zM4 9.500h16M10 9.500V19',
  reports: 'M5 20V11M12 20V4M19 20v-6',
  setup: 'M5 7h8M17 7h2M5 17h2M11 17h8M15 4.500v5M9 14.500v5',
  people: 'M9 11a3.500 3.500 0 1 0 0-7 3.500 3.500 0 0 0 0 7M2.500 20c.500-4 3-6 6.500-6s6 2 6.500 6M16 4.500a3.500 3.500 0 0 1 0 6.500M18 14.500c2 .800 3.200 2.700 3.500 5.500',
  search: 'M10.500 4a6.500 6.500 0 1 0 0 13 6.500 6.500 0 0 0 0-13M15.500 15.500 21 21',
  menu: 'M4 7h16M4 12h16M4 17h16',
  close: 'M6 6l12 12M18 6 6 18',
  out: 'M14 4H5v16h9M10 12h11M17 8l4 4-4 4',
  arrow: 'M5 12h14M13 6l6 6-6 6',
  back: 'M19 12H5M11 6l-6 6 6 6',
  up: 'M12 19V5M6 11l6-6 6 6',
  down: 'M12 5v14M6 13l6 6 6-6',
  copy: 'M9 9h11v11H9zM15 9V4H4v11h5',
  bin: 'M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13M10 11v5M14 11v5',
  grip: 'M9 6h.010M9 12h.010M9 18h.010M15 6h.010M15 12h.010M15 18h.010',
  undo: 'M4 9h10a6 6 0 0 1 0 12h-3M8 5 4 9l4 4',
  redo: 'M20 9H10a6 6 0 0 0 0 12h3M16 5l4 4-4 4',
  phone: 'M7.500 3h9v18h-9zM11 18h2',
  tablet: 'M5 3h14v18H5zM11 18h2',
  computer: 'M3 5h18v11H3zM9 20h6M12 16v4',
  layers: 'M12 4 3 9l9 5 9-5zM3 14l9 5 9-5',
  brush: 'M20 4 10 14M8.500 13.500a3.500 3.500 0 0 1 2.500 4c-.500 2.500-4 3-7 2.500 1.500-1 1-2 1.300-3.500a3.500 3.500 0 0 1 3.200-3M14 4.500 19.500 10',
  calendar: 'M4 6h16v14H4zM4 10.500h16M8 3.500v4M16 3.500v4',
  plus: 'M12 5v14M5 12h14',
  sun: 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8M12 2.500v2M12 19.500v2M2.500 12h2M19.500 12h2M5.300 5.300l1.400 1.400M17.300 17.300l1.400 1.400M18.700 5.300l-1.400 1.400M6.700 17.300l-1.400 1.400',
  moon: 'M20 14.500A8.500 8.500 0 0 1 9.500 4 8.500 8.500 0 1 0 20 14.500',
  minus: 'M5 12h14',
  check: 'M4 12.500 9.500 18 20 6.500',
  box: 'M4 8l8-4 8 4v8l-8 4-8-4zM4 8l8 4 8-4M12 12v8',
  scan: 'M4 8V4h4M16 4h4v4M20 16v4h-4M8 20H4v-4M7 9v6M10.500 9v6M14 9v6M17 9v6',
  spark: 'M12 3v5M12 16v5M3 12h5M16 12h5M6 6l3 3M15 15l3 3M18 6l-3 3M9 15l-3 3',
}

export function Sign({ name }: { name: string }) {
  return (
    <svg className="sign" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d={paths[name]} />
    </svg>
  )
}
