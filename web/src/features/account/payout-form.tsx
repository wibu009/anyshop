import { useState } from 'react'
import type { PayoutAccount } from './types'
import { Field, fieldError } from '../../shared/ui/field'
import { t } from '../../shared/i18n/t'

/** The bank account of the shop. A thief would change it first, so the server treats it like the refund limit. */
export function PayoutForm(props: { account: PayoutAccount | null; busy: boolean; error: unknown; onSave: (account: object) => void }) {
  const { account, busy, error, onSave } = props
  const [bankName, setBankName] = useState(account?.bankName ?? '')
  const [bankCode, setBankCode] = useState(account?.bankCode ?? '')
  const [accountNumber, setAccountNumber] = useState(account?.accountNumber ?? '')
  const [holder, setHolder] = useState(account?.holder ?? '')
  return (
    <form
      className="card"
      onSubmit={(e) => {
        e.preventDefault()
        onSave({ bankName, bankCode, accountNumber, holder })
      }}
    >
      <Field label={t('Bank')} error={fieldError(error, 'bankName')}>
        <input value={bankName} onChange={(e) => setBankName(e.target.value)} required maxLength={100} />
      </Field>
      <Field label={t('Account number')} error={fieldError(error, 'accountNumber')}>
        <input value={accountNumber} onChange={(e) => setAccountNumber(e.target.value)} required maxLength={40} autoComplete="off" />
      </Field>
      <Field label={t('Name of the account holder')} error={fieldError(error, 'holder')}>
        <input value={holder} onChange={(e) => setHolder(e.target.value)} required maxLength={100} />
      </Field>
      <Field label={t('VietQR code of the bank, 6 digits (optional, for a QR code)')} error={fieldError(error, 'bankCode')}>
        <input value={bankCode} onChange={(e) => setBankCode(e.target.value)} maxLength={6} inputMode="numeric" />
      </Field>
      <button disabled={busy}>{t('Change the account')}</button>{' '}
      {account && (
        <button type="button" className="secondary" disabled={busy} onClick={() => confirm(t('Stop taking bank transfers?')) && onSave({})}>
          {t('Take no transfers')}
        </button>
      )}
    </form>
  )
}
