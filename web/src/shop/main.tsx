import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { App } from './app'
import './shop.css'
import './creative.css'

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
