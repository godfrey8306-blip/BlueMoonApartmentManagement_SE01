/** Sửa số lượng và hạn nộp của một khoản phải thu; đơn giá giữ nguyên. */
import { useState, type FormEvent } from 'react'
import { Feedback } from '../Feedback'
import { Modal } from '../Modal'
import { useUI } from '../../context/UIContext'
import { dateInputToIso, formatDate, formatMoney, formatNumber, isoDatePart } from '../../lib/format'
import { feeChargesApi } from '../../lib/services'
import type { FeeCharge } from '../../types/models'

interface Props {
  charge: FeeCharge
  onClose: () => void
  onSaved: () => void
}

export function ChargeEditDialog({ charge, onClose, onSaved }: Props) {
  const { confirm } = useUI()
  const [form, setForm] = useState({ quantity: String(charge.quantity), dueDate: isoDatePart(charge.dueDate) })
  const [error, setError] = useState<string>()

  async function save(e: FormEvent) {
    e.preventDefault()
    const quantity = Number(form.quantity)
    if (!(quantity >= 0.01)) return setError('Số lượng phải ≥ 0,01.')
    const newTotal = quantity * charge.unitPrice
    if (newTotal < charge.paidAmount) return setError('Tổng tiền mới không được nhỏ hơn số đã thu.')
    setError(undefined)
    const ok = await confirm(`Cập nhật khoản "${charge.feeCategoryName}" của căn ${charge.apartmentCode}?`, {
      title: 'Xác nhận sửa khoản phải thu',
      confirmText: 'Lưu thay đổi',
      details: [
        ['Số lượng', `${formatNumber(charge.quantity)} → ${formatNumber(quantity)} ${charge.feeCategoryUnit}`],
        ['Thành tiền', `${formatMoney(charge.totalAmount)} → ${formatMoney(newTotal)}`],
        ['Hạn nộp', `${formatDate(charge.dueDate)} → ${formatDate(form.dueDate)}`],
      ],
      onConfirm: () => feeChargesApi.update(charge.id, { quantity, dueDate: dateInputToIso(form.dueDate) }),
    })
    if (ok) onSaved()
  }

  return (
    <Modal
      open
      title="Sửa khoản phải thu"
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Hủy
          </button>
          <button type="submit" form="charge-edit" className="btn btn-primary">
            Tiếp tục
          </button>
        </>
      }
    >
      <Feedback error={error} />
      <dl className="detail-list mb-16">
        <dt>Căn hộ</dt>
        <dd>{charge.apartmentCode}</dd>
        <dt>Khoản thu</dt>
        <dd>
          {charge.feeCategoryName} — {formatMoney(charge.unitPrice)}/{charge.feeCategoryUnit}
        </dd>
        <dt>Đã thu</dt>
        <dd>{formatMoney(charge.paidAmount)}</dd>
      </dl>
      <form id="charge-edit" className="form-grid" onSubmit={save} noValidate>
        <div className="field">
          <label htmlFor="e-qty">Số lượng *</label>
          <input id="e-qty" type="number" min={0.01} step="any" value={form.quantity} onChange={(e) => setForm({ ...form, quantity: e.target.value })} />
          <span className="hint">Thành tiền: {formatMoney((Number(form.quantity) || 0) * charge.unitPrice)}</span>
        </div>
        <div className="field">
          <label htmlFor="e-due">Hạn nộp</label>
          <input id="e-due" type="date" value={form.dueDate} onChange={(e) => setForm({ ...form, dueDate: e.target.value })} />
        </div>
      </form>
    </Modal>
  )
}
