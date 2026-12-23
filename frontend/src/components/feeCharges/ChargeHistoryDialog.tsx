/** Các lần thanh toán đã ghi nhận cho một khoản phải thu. */
import { DataState } from '../DataState'
import { Modal } from '../Modal'
import { useAsync } from '../../hooks/useAsync'
import { formatDate, formatDateTime, formatMoney } from '../../lib/format'
import { paymentsApi } from '../../lib/services'
import type { FeeCharge } from '../../types/models'

interface Props {
  charge: FeeCharge
  onClose: () => void
}

export function ChargeHistoryDialog({ charge, onClose }: Props) {
  const history = useAsync(() => paymentsApi.byFeeCharge(charge.id), [charge.id])

  return (
    <Modal open title={`Lịch sử thanh toán — ${charge.apartmentCode} · ${charge.feeCategoryName}`} onClose={onClose}>
      <p className="text-muted" style={{ marginTop: 0 }}>
        Tổng {formatMoney(charge.totalAmount)} · Đã thu {formatMoney(charge.paidAmount)} · Còn nợ {formatMoney(charge.outstandingAmount)} · Hạn{' '}
        {formatDate(charge.dueDate)}
      </p>
      <DataState loading={history.loading} error={history.error} empty={!history.data?.length} emptyText="Chưa có thanh toán nào cho khoản này.">
        <table>
          <thead>
            <tr>
              <th>Mã phiếu</th>
              <th>Ngày</th>
              <th>Phương thức</th>
              <th className="text-right">Số tiền</th>
            </tr>
          </thead>
          <tbody>
            {history.data?.map((h) => (
              <tr key={`${h.paymentId}-${h.receiptNumber}`}>
                <td className="fw-bold">{h.receiptNumber}</td>
                <td>{formatDateTime(h.paymentDate)}</td>
                <td>{h.paymentMethod}</td>
                <td className="text-right">{formatMoney(h.amount)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </DataState>
    </Modal>
  )
}
