/** Bản xem trước danh sách phải thu, tải được ra CSV để kiểm tra trước khi lập. */
import { exportCsv, formatDate, formatMoney, formatNumber } from '../../lib/format'
import type { FeeCategory, FeeChargeGenerateResult, FeeCollection } from '../../types/models'

interface Props {
  preview: FeeChargeGenerateResult
  category: FeeCategory
  collection: FeeCollection
}

/** "Phí quản lý" → "phi-quan-ly", dùng cho tên file. */
function slug(text: string) {
  return text
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd')
    .replace(/Đ/g, 'D')
    .replace(/[^a-zA-Z0-9]+/g, '-')
    .toLowerCase()
}

export function ChargePreviewTable({ preview, category, collection }: Props) {
  const newCount = preview.apartmentCount - preview.existingCount

  /** Xuất toàn bộ danh sách, kể cả căn bị bỏ qua. */
  function downloadCsv() {
    const due = formatDate(preview.dueDate)
    const rows: (string | number)[][] = preview.rows.map((r) => [
      r.apartmentCode,
      r.building,
      r.householdCode ?? '',
      r.headOfHousehold ?? '',
      category.name,
      r.quantity,
      category.unit,
      preview.unitPrice,
      r.amount,
      due,
      r.exists ? 'Đã có — bỏ qua' : 'Sẽ lập mới',
    ])
    rows.push([])
    rows.push(['TỔNG SẼ LẬP', '', '', '', '', '', '', '', preview.totalAmount, '', `${newCount} khoản`])
    rows.push(['BỎ QUA (đã có)', '', '', '', '', '', '', '', '', '', `${preview.existingCount} căn`])
    exportCsv(
      `xem-truoc-phai-thu-${collection.month}-${collection.year}-${slug(category.name)}.csv`,
      ['Căn hộ', 'Tòa', 'Mã hộ', 'Chủ hộ', 'Khoản thu', 'Số lượng', 'Đơn vị', 'Đơn giá', 'Thành tiền', 'Hạn nộp', 'Ghi chú'],
      rows,
    )
  }

  return (
    <>
      <div className="alert alert-info" style={{ display: 'flex', justifyContent: 'space-between', gap: 12, alignItems: 'center', flexWrap: 'wrap' }}>
        <span>
          <strong>{preview.apartmentCount}</strong> căn hộ · <strong>{preview.existingCount}</strong> đã có khoản này (bỏ qua) · sẽ lập <strong>{newCount}</strong>{' '}
          khoản, đơn giá {formatMoney(preview.unitPrice)}, tổng <strong>{formatMoney(preview.totalAmount)}</strong>, hạn {formatDate(preview.dueDate)}.
        </span>
        <button type="button" className="btn btn-secondary btn-sm" onClick={downloadCsv}>
          ⬇ Tải CSV xem trước
        </button>
      </div>
      <div className="table-wrap" style={{ maxHeight: 300, overflowY: 'auto' }}>
        <table>
          <thead>
            <tr>
              <th>Căn hộ</th>
              <th>Hộ / chủ hộ</th>
              <th className="text-right">Số lượng</th>
              <th className="text-right">Thành tiền</th>
              <th>Ghi chú</th>
            </tr>
          </thead>
          <tbody>
            {preview.rows.map((r) => (
              <tr key={r.apartmentId} className={r.exists ? 'row-muted' : undefined}>
                <td>{r.apartmentCode}</td>
                <td>
                  {r.householdCode ?? <span className="text-muted">Chưa có hộ</span>}
                  {r.headOfHousehold && <span className="text-muted small"> · {r.headOfHousehold}</span>}
                </td>
                <td className="text-right">
                  {formatNumber(r.quantity)} {category.unit}
                </td>
                <td className="text-right">{formatMoney(r.amount)}</td>
                <td>{r.exists ? 'Đã có — bỏ qua' : 'Sẽ lập mới'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </>
  )
}
