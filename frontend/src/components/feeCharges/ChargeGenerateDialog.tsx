/**
 * Lập danh sách phải thu của một khoản cho mọi căn hộ trong đợt thu.
 * Máy chủ tính bản xem trước → người dùng xác nhận → ghi tất cả trong một giao dịch.
 */
import { useState } from 'react'
import { Loading } from '../DataState'
import { Feedback } from '../Feedback'
import { Modal } from '../Modal'
import { ChargePreviewTable } from './ChargePreviewTable'
import { useUI } from '../../context/UIContext'
import { errorMessage } from '../../lib/errors'
import { CALCULATION_METHODS, dateInputToIso, formatDate, formatMoney, label } from '../../lib/format'
import { feeChargesApi } from '../../lib/services'
import type { FeeCategory, FeeChargeGenerateResult, FeeCollection } from '../../types/models'

interface Props {
  /** Các đợt thu đang mở. */
  collections: FeeCollection[]
  /** Các khoản thu bắt buộc có đơn giá. */
  categories: FeeCategory[]
  defaultCollectionId: string
  onClose: () => void
  onGenerated: (feeCollectionId: string, feeCategoryId: string, message: string) => void
}

export function ChargeGenerateDialog({ collections, categories, defaultCollectionId, onClose, onGenerated }: Props) {
  const { confirm } = useUI()
  const [form, setForm] = useState({
    feeCollectionId: defaultCollectionId,
    feeCategoryId: '',
    mode: 'auto' as 'auto' | 'fixed',
    fixedQuantity: '1',
    onlyOccupied: true,
    dueDate: '',
  })
  const [error, setError] = useState<string>()
  const [preview, setPreview] = useState<FeeChargeGenerateResult | null>(null)
  const [previewing, setPreviewing] = useState(false)

  const category = categories.find((c) => String(c.id) === form.feeCategoryId)
  const collection = collections.find((c) => String(c.id) === form.feeCollectionId)
  const newCount = preview ? preview.apartmentCount - preview.existingCount : 0

  /** Đổi bất kỳ ô nào thì phải xem trước lại. */
  function change(patch: Partial<typeof form>) {
    setForm({ ...form, ...patch })
    setPreview(null)
  }

  function send(previewOnly: boolean) {
    return feeChargesApi.generate({
      feeCollectionId: Number(form.feeCollectionId),
      feeCategoryId: Number(form.feeCategoryId),
      mode: form.mode,
      fixedQuantity: form.mode === 'fixed' ? Number(form.fixedQuantity) : null,
      onlyOccupied: form.onlyOccupied,
      dueDate: dateInputToIso(form.dueDate),
      preview: previewOnly,
    })
  }

  async function runPreview() {
    if (!form.feeCollectionId) return setError('Vui lòng chọn đợt thu đang mở.')
    if (!form.feeCategoryId) return setError('Vui lòng chọn khoản thu.')
    if (form.mode === 'fixed' && !(Number(form.fixedQuantity) >= 0.01)) return setError('Số lượng cố định phải ≥ 0,01.')
    setError(undefined)
    setPreviewing(true)
    try {
      setPreview(await send(true))
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setPreviewing(false)
    }
  }

  async function generate() {
    if (!preview || !category) return
    let created = 0
    const ok = await confirm(`Lập ${newCount} khoản phải thu "${category.name}"?`, {
      title: 'Xác nhận lập danh sách phải thu',
      confirmText: `Lập ${newCount} khoản`,
      details: [
        ['Đợt thu', collection?.name ?? ''],
        ['Khoản thu', `${category.name} — ${formatMoney(preview.unitPrice)}/${category.unit}`],
        ['Số căn hộ', `${newCount} (bỏ qua ${preview.existingCount} căn đã có)`],
        ['Tổng tiền', formatMoney(preview.totalAmount)],
        ['Hạn nộp', formatDate(preview.dueDate)],
      ],
      warning: 'Các khoản sẽ hiển thị ngay trong công nợ của từng căn hộ. Kế toán / ban quản trị khác sẽ nhận thông báo.',
      onConfirm: async () => {
        created = (await send(false)).createdCount
      },
    })
    if (ok) onGenerated(form.feeCollectionId, form.feeCategoryId, `Đã lập ${created} khoản phải thu "${category.name}".`)
  }

  return (
    <Modal
      open
      size="lg"
      title="Lập danh sách phải thu theo kỳ"
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Đóng
          </button>
          <button type="button" className="btn btn-secondary" onClick={runPreview} disabled={previewing}>
            {previewing ? 'Đang tính…' : '1. Xem trước'}
          </button>
          <button type="button" className="btn btn-primary" onClick={generate} disabled={newCount === 0}>
            2. Lập {newCount} khoản
          </button>
        </>
      }
    >
      <Feedback error={error} />
      <div className="form-grid mb-16">
        <div className="field">
          <label htmlFor="g-col">Đợt thu * (đang mở)</label>
          <select id="g-col" value={form.feeCollectionId} onChange={(e) => change({ feeCollectionId: e.target.value })}>
            <option value="">— Chọn —</option>
            {collections.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name} (hạn {formatDate(c.dueDate)})
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="g-cat">Khoản thu bắt buộc *</label>
          <select id="g-cat" value={form.feeCategoryId} onChange={(e) => change({ feeCategoryId: e.target.value })}>
            <option value="">— Chọn —</option>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name} — {formatMoney(c.unitPrice)}/{c.unit}
              </option>
            ))}
          </select>
          <span className="hint">Khoản thu hộ dùng "Nhập hóa đơn thu hộ"; khoản tự nguyện ở trang Đóng góp.</span>
        </div>
        <div className="field">
          <label>Cách xác định số lượng</label>
          <label className="check">
            <input type="radio" name="mode" checked={form.mode === 'auto'} onChange={() => change({ mode: 'auto' })} />
            Tự động — {category ? label(CALCULATION_METHODS, category.calculationMethod) : 'theo cách tính của khoản thu'}
          </label>
          <label className="check">
            <input type="radio" name="mode" checked={form.mode === 'fixed'} onChange={() => change({ mode: 'fixed' })} />
            Cố định cho mọi căn:
            <input
              type="number"
              min={0.01}
              step="any"
              className="select-sm"
              style={{ width: 90 }}
              value={form.fixedQuantity}
              disabled={form.mode !== 'fixed'}
              onChange={(e) => change({ fixedQuantity: e.target.value })}
            />
          </label>
        </div>
        <div className="field">
          <label htmlFor="g-due">Hạn nộp riêng</label>
          <input id="g-due" type="date" value={form.dueDate} onChange={(e) => change({ dueDate: e.target.value })} />
          <span className="hint">Bỏ trống = {collection ? formatDate(collection.dueDate) : 'hạn của đợt thu'}.</span>
          <label className="check" style={{ marginTop: 6 }}>
            <input type="checkbox" checked={form.onlyOccupied} onChange={(e) => change({ onlyOccupied: e.target.checked })} />
            Chỉ căn hộ có hộ gia đình đang ở
          </label>
        </div>
      </div>

      {previewing && <Loading text="Đang tính danh sách trên máy chủ…" />}
      {preview && !previewing && category && collection && <ChargePreviewTable preview={preview} category={category} collection={collection} />}
    </Modal>
  )
}
