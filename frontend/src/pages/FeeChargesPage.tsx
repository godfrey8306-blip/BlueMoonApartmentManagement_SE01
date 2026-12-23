/**
 * FeeChargesPage.tsx — /fee-charges (C3 · PBI-011, PBI-014, PBI-015 / US-009)
 *  - Lọc nhanh: Còn nợ / Quá hạn / Sắp đến hạn / Đã thanh toán; lọc theo đợt, khoản, tòa, căn/hộ/chủ hộ.
 *  - Thẻ tổng (phải thu / đã thu / còn nợ) tính trên TOÀN BỘ tập lọc (header từ server).
 *  - Chọn nhiều dòng → gửi nhắc nợ cho các căn quá hạn.
 *  - Sửa, thêm, lập danh sách, nhập hóa đơn, lịch sử: mỗi hộp thoại một file trong components/feeCharges.
 */
import { useState } from 'react'
import { Link } from 'react-router-dom'
import { PageHeader } from '../components/PageHeader'
import { DataTable, Pagination, type Column } from '../components/DataTable'
import { BuildingFilter, FilterBar, SearchInput, SelectFilter } from '../components/Filters'
import { ChargeStatus, DueDate } from '../components/FeeBadges'
import { ChargeCreateDialog } from '../components/feeCharges/ChargeCreateDialog'
import { ChargeEditDialog } from '../components/feeCharges/ChargeEditDialog'
import { ChargeGenerateDialog } from '../components/feeCharges/ChargeGenerateDialog'
import { ChargeHistoryDialog } from '../components/feeCharges/ChargeHistoryDialog'
import { ChargeSummary } from '../components/feeCharges/ChargeSummary'
import { ProviderBillDialog } from '../components/feeCharges/ProviderBillDialog'
import { useListQuery } from '../hooks/useListQuery'
import { useAsync } from '../hooks/useAsync'
import { useUI } from '../context/UIContext'
import { feeCategoriesApi, feeChargesApi, feeCollectionsApi, fetchAllPages, notificationsApi } from '../lib/services'
import { errorMessage } from '../lib/errors'
import { CHARGE_STATUS_LABELS, exportCsv, formatDate, formatMoney, formatNumber, label, todayInput } from '../lib/format'
import type { FeeCharge } from '../types/models'

const FILTERS = ['view', 'q', 'feeCollectionId', 'feeCategoryId', 'building', 'status', 'apartmentId'] as const
const VIEWS = [
  { value: '', label: 'Tất cả' },
  { value: 'outstanding', label: 'Còn nợ' },
  { value: 'overdue', label: 'Quá hạn', tone: 'danger' },
  { value: 'dueSoon', label: 'Sắp đến hạn (7 ngày)', tone: 'warning' },
  { value: 'paid', label: 'Đã thanh toán' },
]

/** Chuyển "view" thành tham số API. */
function toApiParams(p: Record<string, string | number>) {
  const { view, ...rest } = p as Record<string, string | number> & { view?: string }
  const extra: Record<string, string> = {}
  if (view === 'outstanding') extra.outstanding = 'true'
  if (view === 'overdue') extra.overdue = 'true'
  if (view === 'dueSoon') extra.dueSoon = 'true'
  if (view === 'paid') extra.status = 'Paid'
  return { ...rest, ...extra }
}

export function FeeChargesPage() {
  const { toast, confirm } = useUI()
  const list = useListQuery(FILTERS, (p) => feeChargesApi.list(toApiParams(p)))
  const { filters, setFilter } = list

  const collections = useAsync(() => feeCollectionsApi.list(), [])
  const categories = useAsync(() => feeCategoriesApi.list(), [])
  const alerts = useAsync(() => notificationsApi.alerts(), [list.data])

  const openCollections = (collections.data ?? []).filter((c) => c.status === 'Open')
  const mandatoryCategories = (categories.data ?? []).filter((c) => c.isActive && c.isMandatory)
  const billCategories = mandatoryCategories.filter((c) => c.calculationMethod === 'ProviderBill')
  const pricedCategories = mandatoryCategories.filter((c) => c.calculationMethod !== 'ProviderBill')
  // Đợt đang lọc nếu còn mở, không thì đợt mở mới nhất
  const defaultCollection = openCollections.find((c) => String(c.id) === filters.feeCollectionId) ?? openCollections[0]
  const defaultCollectionId = defaultCollection ? String(defaultCollection.id) : ''

  // Hộp thoại đang mở
  const [editing, setEditing] = useState<FeeCharge | null>(null)
  const [historyOf, setHistoryOf] = useState<FeeCharge | null>(null)
  const [creating, setCreating] = useState(false)
  const [generating, setGenerating] = useState(false)
  const [importing, setImporting] = useState(false)

  const [selected, setSelected] = useState<Set<string | number>>(new Set())
  const [exporting, setExporting] = useState<string>()

  // ── Nhắc nợ ─────────────────────────────────────────────
  const selectedRows = (list.data?.items ?? []).filter((c) => selected.has(c.id))
  const selectedOverdueApartments = [...new Set(selectedRows.filter((c) => c.isOverdue).map((c) => c.apartmentId))]

  async function remind(apartmentIds: number[] | null) {
    let result = { noticeCount: 0, notifiedAccountCount: 0, totalAmount: 0 }
    const scope = apartmentIds ? `${apartmentIds.length} căn hộ đã chọn` : `tất cả ${alerts.data?.overdueApartmentCount ?? ''} căn hộ có khoản quá hạn`
    const ok = await confirm(`Gửi nhắc nợ quá hạn cho ${scope}?`, {
      title: 'Gửi nhắc nợ',
      confirmText: 'Gửi nhắc nợ',
      details: apartmentIds
        ? [['Căn hộ', selectedRows.filter((c) => c.isOverdue).map((c) => c.apartmentCode).filter((v, i, a) => a.indexOf(v) === i).join(', ')]]
        : [
            ['Số căn quá hạn', String(alerts.data?.overdueApartmentCount ?? '—')],
            ['Tổng quá hạn', formatMoney(alerts.data?.overdueAmount ?? 0)],
          ],
      warning: 'Mỗi căn sẽ có một giấy nhắc nợ (in được) và hộ có tài khoản cổng cư dân nhận thông báo ngay.',
      onConfirm: async () => {
        result = await feeChargesApi.remind({ apartmentIds })
      },
    })
    if (!ok) return
    toast.success(`Đã nhắc nợ ${result.noticeCount} căn (${formatMoney(result.totalAmount)}), ${result.notifiedAccountCount} tài khoản cư dân nhận thông báo.`)
    setSelected(new Set())
    window.dispatchEvent(new Event('notifications:changed'))
  }

  /** Lọc danh sách về đúng các khoản vừa lập. */
  function showNewCharges(feeCollectionId: string, feeCategoryId: string, message: string) {
    toast.success(message)
    list.setFilters({ feeCollectionId, feeCategoryId, view: '' })
    list.reload()
  }

  async function handleDelete(c: FeeCharge) {
    const ok = await confirm(`Xóa khoản "${c.feeCategoryName}" của căn ${c.apartmentCode}?`, {
      title: 'Xóa khoản phải thu',
      danger: true,
      confirmText: 'Xóa',
      details: [
        ['Đợt thu', c.feeCollectionName],
        ['Số tiền', formatMoney(c.totalAmount)],
      ],
      warning: 'Chỉ xóa được khoản chưa có thanh toán.',
      onConfirm: () => feeChargesApi.remove(c.id),
    })
    if (!ok) return
    toast.success('Đã xóa khoản phải thu.')
    list.reload()
  }

  async function handleExport() {
    setExporting('Đang tải…')
    try {
      const all = await fetchAllPages<FeeCharge>('/fee-charges', toApiParams(list.params), (n, t) => setExporting(`Đang tải ${n}/${t}…`))
      exportCsv(
        `cong-no-${todayInput()}.csv`,
        ['Căn hộ', 'Tòa', 'Đợt thu', 'Khoản thu', 'Số lượng', 'Đơn giá', 'Tổng tiền', 'Đã thu', 'Còn nợ', 'Hạn nộp', 'Số ngày quá hạn', 'Trạng thái'],
        all.map((c) => [
          c.apartmentCode,
          c.apartmentBuilding,
          c.feeCollectionName,
          c.feeCategoryName,
          c.quantity,
          c.unitPrice,
          c.totalAmount,
          c.paidAmount,
          c.outstandingAmount,
          formatDate(c.dueDate),
          c.daysOverdue || '',
          label(CHARGE_STATUS_LABELS, c.status),
        ]),
      )
    } catch (err) {
      toast.error(errorMessage(err))
    } finally {
      setExporting(undefined)
    }
  }

  const columns: Column<FeeCharge>[] = [
    {
      key: 'apt',
      header: 'Căn hộ',
      sortKey: 'apartment',
      render: (c) => (
        <>
          <span className="fw-bold">{c.apartmentCode}</span> <span className="text-muted small">· {c.apartmentBuilding}</span>
        </>
      ),
    },
    {
      key: 'col',
      header: 'Đợt thu',
      sortKey: 'collection',
      render: (c) => (
        <>
          {String(c.feeCollectionMonth).padStart(2, '0')}/{c.feeCollectionYear}
          {c.feeCollectionStatus !== 'Open' && <span className="text-muted small"> · {c.feeCollectionStatus === 'Closed' ? 'đã đóng' : 'đã hủy'}</span>}
        </>
      ),
    },
    { key: 'cat', header: 'Khoản thu', sortKey: 'category', render: (c) => c.feeCategoryName },
    {
      key: 'qty',
      header: 'Số lượng',
      align: 'right',
      render: (c) => (
        <>
          {formatNumber(c.quantity)} <span className="text-muted small">{c.feeCategoryUnit}</span>
        </>
      ),
    },
    { key: 'total', header: 'Tổng tiền', sortKey: 'total', align: 'right', render: (c) => <span className="fw-bold">{formatMoney(c.totalAmount)}</span> },
    { key: 'paid', header: 'Đã thu', sortKey: 'paid', align: 'right', render: (c) => <span className="text-success">{formatMoney(c.paidAmount)}</span> },
    {
      key: 'out',
      header: 'Còn nợ',
      sortKey: 'outstanding',
      align: 'right',
      render: (c) => <span className={c.outstandingAmount > 0 ? 'text-danger fw-bold' : 'text-muted'}>{formatMoney(c.outstandingAmount)}</span>,
    },
    { key: 'due', header: 'Hạn nộp', sortKey: 'due', render: (c) => <DueDate charge={c} /> },
    { key: 'status', header: 'Trạng thái', sortKey: 'status', render: (c) => <ChargeStatus charge={c} /> },
    {
      key: 'actions',
      header: '',
      align: 'right',
      render: (c) => (
        <div className="actions">
          {c.outstandingAmount > 0 && c.feeCollectionStatus !== 'Cancelled' && (
            <Link className="btn btn-primary btn-sm" to={`/payments?new=1&apartmentId=${c.apartmentId}&feeChargeId=${c.id}`}>
              Thu tiền
            </Link>
          )}
          <button type="button" className="btn btn-ghost btn-sm" onClick={() => setHistoryOf(c)}>
            Lịch sử
          </button>
          {c.feeCollectionStatus === 'Open' && (
            <button
              type="button"
              className="btn btn-secondary btn-sm"
              onClick={() => setEditing(c)}
            >
              Sửa
            </button>
          )}
          {c.paidAmount === 0 && (
            <button type="button" className="btn btn-danger btn-sm" onClick={() => handleDelete(c)}>
              Xóa
            </button>
          )}
        </div>
      ),
    },
  ]

  return (
    <>
      <PageHeader
        title="Công nợ & Khoản phải thu"
        description="Lập danh sách phải thu theo kỳ, theo dõi hạn nộp, quá hạn và nhắc nợ."
        action={
          <div className="btn-group">
            <button type="button" className="btn btn-secondary" onClick={handleExport} disabled={!!exporting || !list.data?.total}>
              {exporting ?? '⬇ Xuất CSV'}
            </button>
            <button type="button" className="btn btn-secondary" onClick={() => setCreating(true)}>
              + Thêm 1 khoản
            </button>
            <button type="button" className="btn btn-secondary" onClick={() => setImporting(true)}>
              🧾 Nhập hóa đơn thu hộ
            </button>
            <button type="button" className="btn btn-primary" onClick={() => setGenerating(true)}>
              ⚡ Lập danh sách phải thu
            </button>
          </div>
        }
      />

      <ChargeSummary totals={list.data} alerts={alerts.data} onShowOverdue={() => setFilter('view', 'overdue')} />

      <div className="card">
        <div className="quick-filters" role="tablist">
          {VIEWS.map((v) => (
            <button
              key={v.value}
              type="button"
              role="tab"
              aria-selected={filters.view === v.value}
              className={`quick-filter ${v.tone ? `tone-${v.tone}` : ''} ${filters.view === v.value ? 'active' : ''}`}
              onClick={() => setFilter('view', v.value)}
            >
              {v.label}
              {v.value === 'overdue' && alerts.data ? <span className="count">{alerts.data.overdueChargeCount}</span> : null}
              {v.value === 'dueSoon' && alerts.data ? <span className="count">{alerts.data.dueSoonChargeCount}</span> : null}
            </button>
          ))}
          <button type="button" className="btn btn-danger btn-sm" style={{ marginLeft: 'auto' }} onClick={() => remind(null)} disabled={!alerts.data?.overdueApartmentCount}>
            ⏰ Nhắc nợ tất cả căn quá hạn
          </button>
        </div>

        <FilterBar
          activeCount={list.activeFilterCount - (filters.view ? 1 : 0)}
          onClear={() => list.setFilters({ q: '', feeCollectionId: '', feeCategoryId: '', building: '', status: '', apartmentId: '' })}
          advanced={
            <SelectFilter
              id="ch-status"
              label="Trạng thái thanh toán"
              value={filters.status}
              onChange={(v) => setFilter('status', v)}
              options={Object.entries(CHARGE_STATUS_LABELS).map(([value, l]) => ({ value, label: l }))}
            />
          }
        >
          <SearchInput id="ch-q" label="Mã căn / mã hộ / tên chủ hộ" value={filters.q} onChange={(v) => setFilter('q', v)} />
          <SelectFilter
            id="ch-col"
            label="Đợt thu"
            value={filters.feeCollectionId}
            onChange={(v) => setFilter('feeCollectionId', v)}
            options={(collections.data ?? []).map((c) => ({ value: String(c.id), label: `${c.name}${c.status !== 'Open' ? ` (${label({ Closed: 'đã đóng', Cancelled: 'đã hủy' }, c.status)})` : ''}` }))}
          />
          <SelectFilter
            id="ch-cat"
            label="Khoản thu"
            value={filters.feeCategoryId}
            onChange={(v) => setFilter('feeCategoryId', v)}
            options={(categories.data ?? []).map((c) => ({ value: String(c.id), label: c.name }))}
          />
          <BuildingFilter value={filters.building} onChange={(v) => setFilter('building', v)} />
        </FilterBar>

        {selected.size > 0 && (
          <div className="bulk-bar">
            Đã chọn {selected.size} khoản · {selectedOverdueApartments.length} căn quá hạn
            <button type="button" className="btn btn-danger btn-sm" disabled={selectedOverdueApartments.length === 0} onClick={() => remind(selectedOverdueApartments)}>
              ⏰ Nhắc nợ căn đã chọn
            </button>
            <button type="button" className="btn btn-ghost btn-sm" onClick={() => setSelected(new Set())}>
              Bỏ chọn
            </button>
          </div>
        )}

        <DataTable
          columns={columns}
          rows={list.data?.items}
          rowKey={(c) => c.id}
          loading={list.loading}
          error={list.error}
          onRetry={list.reload}
          sort={list.sort}
          onSort={list.setSort}
          selectable
          selected={selected}
          onSelectedChange={setSelected}
          rowClassName={(c) => (c.isOverdue ? 'row-overdue' : undefined)}
          emptyText={filters.view === 'overdue' ? 'Không có khoản nào quá hạn. 🎉' : 'Không có khoản phải thu phù hợp.'}
        />
        {list.data && <Pagination page={list.page} pageSize={list.pageSize} total={list.data.total} onPage={list.setPage} onPageSize={list.setPageSize} />}
      </div>

      {editing && (
        <ChargeEditDialog
          charge={editing}
          onClose={() => setEditing(null)}
          onSaved={() => {
            setEditing(null)
            toast.success('Đã cập nhật khoản phải thu.')
            list.reload()
          }}
        />
      )}
      {historyOf && <ChargeHistoryDialog charge={historyOf} onClose={() => setHistoryOf(null)} />}
      {creating && (
        <ChargeCreateDialog
          collections={openCollections}
          categories={pricedCategories}
          onClose={() => setCreating(false)}
          onSaved={() => {
            setCreating(false)
            toast.success('Đã thêm khoản phải thu.')
            list.reload()
          }}
        />
      )}
      {generating && (
        <ChargeGenerateDialog
          collections={openCollections}
          categories={pricedCategories}
          defaultCollectionId={defaultCollectionId}
          onClose={() => setGenerating(false)}
          onGenerated={(feeCollectionId, feeCategoryId, message) => {
            setGenerating(false)
            showNewCharges(feeCollectionId, feeCategoryId, message)
          }}
        />
      )}
      {importing && (
        <ProviderBillDialog
          collections={openCollections}
          categories={billCategories}
          defaultCollectionId={defaultCollectionId}
          onClose={() => setImporting(false)}
          onImported={(feeCollectionId, feeCategoryId, count) => {
            setImporting(false)
            showNewCharges(feeCollectionId, feeCategoryId, `Đã ghi ${count} khoản thu hộ.`)
          }}
        />
      )}
    </>
  )
}
