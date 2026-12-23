/** Thêm một khoản phải thu cho một căn hộ. */
import { useState, type FormEvent } from 'react'
import { AsyncCombobox } from '../AsyncCombobox'
import { Feedback } from '../Feedback'
import { Modal } from '../Modal'
import { useUI } from '../../context/UIContext'
import { dateInputToIso, formatDate, formatMoney, formatNumber } from '../../lib/format'
import { feeChargesApi } from '../../lib/services'
import type { FeeCategory, FeeCollection } from '../../types/models'

interface Props {
  /** Các đợt thu đang mở. */
  collections: FeeCollection[]
  /** Các khoản thu bắt buộc có đơn giá. */
  categories: FeeCategory[]
  onClose: () => void
  onSaved: () => void
}

export function ChargeCreateDialog({ collections, categories, onClose, onSaved }: Props) {
  const { confirm } = useUI()
  const [form, setForm] = useState({
    feeCollectionId: collections[0] ? String(collections[0].id) : '',
    apartmentId: null as number | null,
    feeCategoryId: '',
    quantity: '1',
    dueDate: '',
  })
  const [error, setError] = useState<string>()

  async function save(e: FormEvent) {
    e.preventDefault()
    const { apartmentId } = form
    const quantity = Number(form.quantity)
    if (!form.feeCollectionId) return setError('Vui lòng chọn đợt thu.')
    if (!apartmentId) return setError('Vui lòng chọn căn hộ.')
    if (!form.feeCategoryId) return setError('Vui lòng chọn khoản thu.')
    if (!(quantity >= 0.01)) return setError('Số lượng phải ≥ 0,01.')
    setError(undefined)
    const category = categories.find((c) => String(c.id) === form.feeCategoryId)
    const collection = collections.find((c) => String(c.id) === form.feeCollectionId)
    const ok = await confirm('Thêm khoản phải thu?', {
      title: 'Xác nhận thêm khoản phải thu',
      confirmText: 'Thêm',
      details: [
        ['Đợt thu', collection?.name ?? ''],
        ['Khoản thu', category?.name ?? ''],
        ['Số lượng', `${formatNumber(quantity)} ${category?.unit ?? ''}`],
        ['Đơn giá', 'Theo giá có hiệu lực ở kỳ thu'],
        ['Hạn nộp', form.dueDate ? formatDate(form.dueDate) : 'Theo hạn của đợt thu'],
      ],
      onConfirm: () =>
        feeChargesApi.create({
          feeCollectionId: Number(form.feeCollectionId),
          apartmentId,
          feeCategoryId: Number(form.feeCategoryId),
          quantity,
          dueDate: dateInputToIso(form.dueDate),
        }),
    })
    if (ok) onSaved()
  }

  return (
    <Modal
      open
      title="Thêm khoản phải thu"
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Hủy
          </button>
          <button type="submit" form="charge-single" className="btn btn-primary">
            Tiếp tục
          </button>
        </>
      }
    >
      <Feedback error={error} />
      <form id="charge-single" className="form-grid" onSubmit={save} noValidate>
        <div className="field span-2">
          <label htmlFor="s-col">Đợt thu * (đang mở)</label>
          <select id="s-col" value={form.feeCollectionId} onChange={(e) => setForm({ ...form, feeCollectionId: e.target.value })}>
            <option value="">— Chọn —</option>
            {collections.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name} (hạn {formatDate(c.dueDate)})
              </option>
            ))}
          </select>
        </div>
        <AsyncCombobox kind="apartments" label="Căn hộ" required value={form.apartmentId} onChange={(i) => setForm({ ...form, apartmentId: i?.id ?? null })} />
        <div className="field">
          <label htmlFor="s-cat">Khoản thu *</label>
          <select id="s-cat" value={form.feeCategoryId} onChange={(e) => setForm({ ...form, feeCategoryId: e.target.value })}>
            <option value="">— Chọn —</option>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name} — {formatMoney(c.unitPrice)}/{c.unit}
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="s-qty">Số lượng *</label>
          <input id="s-qty" type="number" min={0.01} step="any" value={form.quantity} onChange={(e) => setForm({ ...form, quantity: e.target.value })} />
        </div>
        <div className="field">
          <label htmlFor="s-due">Hạn nộp riêng</label>
          <input id="s-due" type="date" value={form.dueDate} onChange={(e) => setForm({ ...form, dueDate: e.target.value })} />
          <span className="hint">Bỏ trống = theo hạn của đợt thu.</span>
        </div>
      </form>
    </Modal>
  )
}
