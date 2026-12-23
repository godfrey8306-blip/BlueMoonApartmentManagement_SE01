/**
 * ProviderBillDialog — nhập hóa đơn thu hộ (điện, nước, internet) cho một đợt thu.
 * Dán bảng "mã căn, số tiền" từ Excel/CSV → máy chủ kiểm tra từng dòng → ghi tất cả trong một giao dịch.
 */
import { useState } from 'react'
import { Modal } from '../Modal'
import { Feedback } from '../Feedback'
import { feeChargesApi } from '../../lib/services'
import { errorMessage } from '../../lib/errors'
import { dateInputToIso, formatDate, formatMoney } from '../../lib/format'
import type { FeeCategory, FeeCollection, ProviderBillInputRow, ProviderBillResult } from '../../types/models'

/** Tách văn bản dán vào thành các dòng; trả về chuỗi lỗi nếu có dòng không đọc được. */
export function parseBillRows(text: string): ProviderBillInputRow[] | string {
  const rows: ProviderBillInputRow[] = []
  const lines = text.split(/\r?\n/).map((l) => l.trim())
  for (const [i, line] of lines.entries()) {
    if (!line) continue
    // Cột cách nhau bằng tab, dấu phẩy, chấm phẩy hoặc khoảng trắng; số tiền có thể viết 512.300 hoặc 512,300
    const match = /^([^\s,;]+)[\s,;]+(\d+|\d{1,3}(?:[.,\s]\d{3})+)\s*(?:đ|vnđ|vnd)?$/i.exec(line)
    if (!match) return `Dòng ${i + 1} không đúng dạng "mã căn, số tiền" (số tiền nguyên, tính bằng đồng): ${line}`
    rows.push({ apartmentCode: match[1], amount: Number(match[2].replace(/\D/g, '')) })
  }
  return rows.length ? rows : 'Chưa có dòng dữ liệu nào.'
}

interface Props {
  collections: FeeCollection[]
  categories: FeeCategory[]
  defaultCollectionId?: string
  onClose: () => void
  onImported: (feeCollectionId: string, feeCategoryId: string, count: number) => void
}

export function ProviderBillDialog({ collections, categories, defaultCollectionId, onClose, onImported }: Props) {
  const [collectionId, setCollectionId] = useState(defaultCollectionId ?? '')
  const [categoryId, setCategoryId] = useState(categories.length === 1 ? String(categories[0].id) : '')
  const [dueDate, setDueDate] = useState('')
  const [text, setText] = useState('')
  const [error, setError] = useState<string>()
  const [preview, setPreview] = useState<ProviderBillResult | null>(null)
  const [busy, setBusy] = useState(false)

  /** Đổi bất kỳ ô nào thì phải kiểm tra lại. */
  function change(setter: (v: string) => void) {
    return (e: { target: { value: string } }) => {
      setter(e.target.value)
      setPreview(null)
    }
  }

  async function send(previewOnly: boolean) {
    if (!collectionId) return setError('Vui lòng chọn đợt thu.')
    if (!categoryId) return setError('Vui lòng chọn khoản thu hộ.')
    const rows = parseBillRows(text)
    if (typeof rows === 'string') return setError(rows)
    setError(undefined)
    setBusy(true)
    try {
      const result = await feeChargesApi.importBills({
        feeCollectionId: Number(collectionId),
        feeCategoryId: Number(categoryId),
        dueDate: dateInputToIso(dueDate),
        preview: previewOnly,
        rows,
      })
      if (previewOnly) setPreview(result)
      else onImported(collectionId, categoryId, result.rows.length)
    } catch (err) {
      setError(errorMessage(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Modal
      open
      size="lg"
      title="Nhập hóa đơn thu hộ (điện, nước, internet)"
      onClose={() => !busy && onClose()}
      footer={
        <>
          <button type="button" className="btn btn-secondary" onClick={onClose} disabled={busy}>
            Đóng
          </button>
          <button type="button" className="btn btn-secondary" onClick={() => send(true)} disabled={busy}>
            {busy ? 'Đang xử lý…' : '1. Kiểm tra'}
          </button>
          <button type="button" className="btn btn-primary" onClick={() => send(false)} disabled={busy || !preview || preview.errorCount > 0}>
            2. Ghi {preview && preview.errorCount === 0 ? preview.rows.length : 0} khoản
          </button>
        </>
      }
    >
      <Feedback error={error} />
      {categories.length === 0 && (
        <div className="alert alert-warning">Chưa có khoản thu nào dùng cách tính "Thu hộ theo hóa đơn". Hãy thêm ở Danh mục khoản thu.</div>
      )}
      <div className="form-grid mb-16">
        <div className="field">
          <label htmlFor="b-col">Đợt thu * (đang mở)</label>
          <select id="b-col" value={collectionId} onChange={change(setCollectionId)}>
            <option value="">— Chọn —</option>
            {collections.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name} (hạn {formatDate(c.dueDate)})
              </option>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="b-cat">Khoản thu hộ *</label>
          <select id="b-cat" value={categoryId} onChange={change(setCategoryId)}>
            <option value="">— Chọn —</option>
            {categories.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </select>
        </div>
        <div className="field span-2">
          <label htmlFor="b-rows">Danh sách hóa đơn * (mỗi dòng: mã căn, số tiền)</label>
          <textarea id="b-rows" rows={8} value={text} onChange={change(setText)} placeholder={'A-0101, 512300\nA-0102, 87000'} style={{ fontFamily: 'monospace' }} />
          <span className="hint">Có thể dán thẳng hai cột từ Excel.</span>
        </div>
        <div className="field">
          <label htmlFor="b-due">Hạn nộp riêng</label>
          <input id="b-due" type="date" value={dueDate} onChange={change(setDueDate)} />
          <span className="hint">Bỏ trống = theo hạn của đợt thu.</span>
        </div>
      </div>

      {preview && (
        <>
          <div className={`alert ${preview.errorCount ? 'alert-error' : 'alert-info'}`}>
            {preview.errorCount ? (
              <>
                <strong>{preview.errorCount}</strong> dòng lỗi. Sửa hết rồi kiểm tra lại; chưa có khoản nào được ghi.
              </>
            ) : (
              <>
                <strong>{preview.rows.length}</strong> hóa đơn hợp lệ, tổng <strong>{formatMoney(preview.totalAmount)}</strong>, hạn {formatDate(preview.dueDate)}.
              </>
            )}
          </div>
          <div className="table-wrap" style={{ maxHeight: 260, overflowY: 'auto' }}>
            <table>
              <thead>
                <tr>
                  <th>Hóa đơn thứ</th>
                  <th>Căn hộ</th>
                  <th className="text-right">Số tiền</th>
                  <th>Kết quả</th>
                </tr>
              </thead>
              <tbody>
                {[...preview.rows]
                  .sort((a, b) => Number(!a.error) - Number(!b.error) || a.line - b.line)
                  .map((r) => (
                    <tr key={r.line}>
                      <td>{r.line}</td>
                      <td>{r.apartmentCode}</td>
                      <td className="text-right">{formatMoney(r.amount)}</td>
                      <td className={r.error ? 'text-danger' : 'text-success'}>{r.error ?? 'Hợp lệ'}</td>
                    </tr>
                  ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </Modal>
  )
}
