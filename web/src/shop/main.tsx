import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { loadLanguage } from '../shared/i18n/language'
import { paintPage } from './brightness'
import './shop.css'
import './creative.css'

paintPage()
await loadLanguage()
const { App } = await import('./app')
createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
