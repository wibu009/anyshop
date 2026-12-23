import { Component, type ReactNode } from 'react'

/** Keeps the menu usable when a page fails, instead of leaving an empty screen. */
export class ErrorBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  override state = { failed: false }

  static getDerivedStateFromError() {
    return { failed: true }
  }

  override render() {
    return this.state.failed ? (
      <div className="error" role="alert">
        This page could not be shown. Reload it, or open another page from the menu.
      </div>
    ) : (
      this.props.children
    )
  }
}
