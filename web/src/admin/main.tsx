import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { App } from './app'
import './shared/styles.css'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
