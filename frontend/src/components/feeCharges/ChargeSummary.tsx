/** Bốn thẻ tổng ở đầu trang Công nợ: phải thu, đã thu, còn nợ (theo bộ lọc) và quá hạn (toàn chung cư). */
import { formatMoney, formatNumber } from '../../lib/format'
import type { StaffAlerts } from '../../types/models'

interface Props {
  totals?: { total: number; totalAmount?: number; paidAmount?: number; outstandingAmount?: number }
  alerts?: StaffAlerts
  onShowOverdue: () => void
}

export function ChargeSummary({ totals, alerts, onShowOverdue }: Props) {
  return (
    <div className="grid grid-4 mb-20">
      <div className="card stat-card">
        <div className="stat-label">Phải thu (theo bộ lọc)</div>
        <div className="stat-value">{formatMoney(totals?.totalAmount ?? 0)}</div>
        <div className="stat-sub">{(totals?.total ?? 0).toLocaleString('vi-VN')} khoản</div>
      </div>
      <div className="card stat-card tone-success">
        <div className="stat-label">Đã thu</div>
        <div className="stat-value">{formatMoney(totals?.paidAmount ?? 0)}</div>
        <div className="stat-sub">
          {totals?.totalAmount ? `${formatNumber(((totals.paidAmount ?? 0) / totals.totalAmount) * 100)}% tỷ lệ thu` : ''}
        </div>
      </div>
      <div className="card stat-card tone-warning">
        <div className="stat-label">Còn nợ</div>
        <div className="stat-value">{formatMoney(totals?.outstandingAmount ?? 0)}</div>
        <div className="stat-sub">{alerts ? `${alerts.dueSoonChargeCount} khoản sắp đến hạn` : ''}</div>
      </div>
      <button type="button" className="card stat-card tone-danger text-left" style={{ cursor: 'pointer' }} onClick={onShowOverdue}>
        <div className="stat-label">Quá hạn (toàn chung cư)</div>
        <div className="stat-value text-danger">{formatMoney(alerts?.overdueAmount ?? 0)}</div>
        <div className="stat-sub">{alerts ? `${alerts.overdueApartmentCount} căn · ${alerts.overdueChargeCount} khoản` : ''}</div>
      </button>
    </div>
  )
}
