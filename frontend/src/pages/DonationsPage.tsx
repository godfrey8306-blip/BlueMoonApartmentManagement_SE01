/**
 * DonationsPage.tsx — /donations (US-007 / PBI-008)
 * Đợt quyên góp tự nguyện: số tiền tùy ý, không sinh công nợ.
 * Ban quản trị mở/sửa đợt; cả hai vai trò ghi nhận đóng góp, tổng hợp theo hộ và xuất CSV.
 */
import { useState, type FormEvent } from 'react'
import { PageHeader } from '../components/PageHeader'
import { DataState } from '../components/DataState'
import { AsyncCombobox } from '../components/AsyncCombobox'
import { Modal } from '../components/Modal'
import { StatusBadge } from '../components/StatusBadge'
import { Feedback } from '../components/Feedback'
import { useAsync } from '../hooks/useAsync'
import { useUI } from '../context/UIContext'
import { useAuth } from '../context/AuthContext'
import { donationsApi, feeCategoriesApi } from '../lib/services'
import { errorMessage } from '../lib/errors'
import { PAYMENT_METHODS, dateInputToIso, exportCsv, formatDate, formatMoney, isoDatePart, todayInput } from '../lib/format'
import type { Donation, DonationCampaign } from '../types/models'

interface CampaignForm {
  feeCategoryId: string
  name: string
  purpose: string
  startDate: string
  endDate: string
  isClosed: boolean
}
interface DonationForm {
  apartmentId: number | null
  amount: string
  donatedOn: string
  paymentMethod: string
  note: string
}

function campaignState(c: DonationCampaign) {
  const today = todayInput()
  if (c.isClosed || isoDatePart(c.endDate) < today) return { value: 'Closed', label: 'Đã kết thúc' }
  if (isoDatePart(c.startDate) > today) return { value: 'Upcoming', label: 'Sắp mở' }
  return { value: 'Active', label: 'Đang nhận' }
}

/** Gộp các lần đóng góp theo căn hộ, nhiều tiền nhất trước. */
function byApartment(donations: Donation[]) {
  const groups = new Map<number, { apartmentCode: string; head: string; count: number; total: number }>()
  for (const d of donations) {
    const g = groups.get(d.apartmentId) ?? { apartmentCode: d.apartmentCode, head: d.headOfHousehold ?? '', count: 0, total: 0 }
    g.count++
    g.total += d.amount
    groups.set(d.apartmentId, g)
  }
  return [...groups.values()].sort((a, b) => b.total - a.total)
}

export function DonationsPage() {
  const { toast, confirm } = useUI()
  const { isAdmin } = useAuth()
  const campaigns = useAsync(() => donationsApi.campaigns(), [])
  const funds = useAsync(() => feeCategoriesApi.list({ isActive: true }), [])
  const fundOptions = (funds.data ?? []).filter((c) => !c.isMandatory)

  const [selectedId, setSelectedId] = useState<number | null>(null)
  const current = campaigns.data?.find((c) => c.id === selectedId) ?? campaigns.data?.[0]
  const donations = useAsync(() => donationsApi.donations(current!.id), [current?.id], Boolean(current))
  const [view, setView] = useState<'list' | 'apartment'>('list')

  // ── Đợt quyên góp ───────────────────────────────────────
  const [editing, setEditing] = useState<DonationCampaign | null>(null)
  const [form, setForm] = useState<CampaignForm | null>(null)
  const [formError, setFormError] = useState<string>()
  const [saving, setSaving] = useState(false)

  function openCampaign(c: DonationCampaign | null) {
    setEditing(c)
    setFormError(undefined)
    setForm({
      feeCategoryId: String(c?.feeCategoryId ?? fundOptions[0]?.id ?? ''),
      name: c?.name ?? '',
      purpose: c?.purpose ?? '',
      startDate: c ? isoDatePart(c.startDate) : todayInput(),
      endDate: isoDatePart(c?.endDate),
      isClosed: c?.isClosed ?? false,
    })
  }

  async function saveCampaign(e: FormEvent) {
    e.preventDefault()
    if (!form) return
    if (!form.feeCategoryId) return setFormError('Vui lòng chọn quỹ. Nếu chưa có, thêm khoản thu "Tự nguyện" ở Danh mục khoản thu.')
    if (!form.name.trim()) return setFormError('Vui lòng nhập tên đợt quyên góp.')
    if (!form.purpose.trim()) return setFormError('Vui lòng nhập mục đích.')
    if (!form.startDate || !form.endDate) return setFormError('Vui lòng chọn ngày bắt đầu và kết thúc.')
    if (form.endDate < form.startDate) return setFormError('Ngày kết thúc không được trước ngày bắt đầu.')
    const payload = {
      feeCategoryId: Number(form.feeCategoryId),
      name: form.name.trim(),
      purpose: form.purpose.trim(),
      startDate: dateInputToIso(form.startDate)!,
      endDate: dateInputToIso(form.endDate)!,
      isClosed: form.isClosed,
    }
    setSaving(true)
    setFormError(undefined)
    try {
      if (editing) await donationsApi.updateCampaign(editing.id, payload)
      else setSelectedId((await donationsApi.createCampaign(payload)).id)
      toast.success(editing ? 'Đã cập nhật đợt quyên góp.' : 'Đã mở đợt quyên góp.')
      setForm(null)
      campaigns.reload()
    } catch (err) {
      setFormError(errorMessage(err))
    } finally {
      setSaving(false)
    }
  }

  async function removeCampaign(c: DonationCampaign) {
    const ok = await confirm(`Xóa đợt quyên góp "${c.name}"?`, {
      title: 'Xóa đợt quyên góp',
      danger: true,
      confirmText: 'Xóa',
      warning: 'Chỉ xóa được đợt chưa có ai đóng góp.',
      onConfirm: () => donationsApi.removeCampaign(c.id),
    })
    if (!ok) return
    toast.success('Đã xóa đợt quyên góp.')
    setSelectedId(null)
    campaigns.reload()
  }

  // ── Ghi nhận đóng góp ───────────────────────────────────
  const [donation, setDonation] = useState<DonationForm | null>(null)
  const [donationError, setDonationError] = useState<string>()

  async function saveDonation(e: FormEvent) {
    e.preventDefault()
    if (!donation || !current) return
    const amount = Number(donation.amount)
    if (!donation.apartmentId) return setDonationError('Vui lòng chọn căn hộ.')
    if (!(amount >= 1)) return setDonationError('Số tiền phải từ 1 đồng.')
    if (!donation.donatedOn) return setDonationError('Vui lòng chọn ngày đóng góp.')
    setDonationError(undefined)
    const ok = await confirm(`Ghi nhận ${formatMoney(amount)} cho "${current.name}"?`, {
      title: 'Xác nhận đóng góp',
      confirmText: 'Ghi nhận',
      details: [
        ['Số tiền', formatMoney(amount)],
        ['Ngày', formatDate(donation.donatedOn)],
        ['Hình thức', donation.paymentMethod],
      ],
      warning: 'Đóng góp đã ghi nhận không sửa hoặc xóa được.',
      onConfirm: () =>
        donationsApi.donate(current.id, {
          apartmentId: donation.apartmentId!,
          amount,
          donatedOn: dateInputToIso(donation.donatedOn)!,
          paymentMethod: donation.paymentMethod,
          note: donation.note.trim() || null,
        }),
    })
    if (!ok) return
    toast.success('Đã ghi nhận đóng góp.')
    setDonation(null)
    donations.reload()
    campaigns.reload()
  }

  const rows = donations.data ?? []
  const groups = byApartment(rows)

  function handleExport() {
    if (!current) return
    if (view === 'list')
      exportCsv(
        `dong-gop-${current.id}-${todayInput()}.csv`,
        ['Mã phiếu', 'Căn hộ', 'Chủ hộ', 'Số tiền', 'Ngày', 'Hình thức', 'Ghi chú', 'Người thu'],
        rows.map((d) => [d.receiptNumber, d.apartmentCode, d.headOfHousehold, d.amount, formatDate(d.donatedOn), d.paymentMethod, d.note, d.receivedBy]),
      )
    else
      exportCsv(
        `dong-gop-theo-ho-${current.id}-${todayInput()}.csv`,
        ['Căn hộ', 'Chủ hộ', 'Số lần', 'Tổng tiền'],
        groups.map((g) => [g.apartmentCode, g.head, g.count, g.total]),
      )
  }

  return (
    <>
      <PageHeader
        title="Đóng góp tự nguyện"
        description="Đợt quyên góp do Ban quản trị phát động. Hộ đóng bao nhiêu tùy ý, không tính vào công nợ."
        action={
          isAdmin && (
            <button type="button" className="btn btn-primary" onClick={() => openCampaign(null)}>
              + Mở đợt quyên góp
            </button>
          )
        }
      />

      <div className="card mb-20">
        <DataState loading={campaigns.loading && !campaigns.data} error={campaigns.error} empty={!campaigns.data?.length} emptyText="Chưa có đợt quyên góp nào." onRetry={campaigns.reload}>
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Đợt quyên góp</th>
                  <th>Quỹ</th>
                  <th>Thời gian</th>
                  <th className="text-right">Số căn</th>
                  <th className="text-right">Số lượt</th>
                  <th className="text-right">Tổng tiền</th>
                  <th>Trạng thái</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {campaigns.data?.map((c) => {
                  const state = campaignState(c)
                  return (
                    <tr key={c.id}>
                      <td className="wrap">
                        <div className="fw-bold">{c.name}</div>
                        <div className="text-muted small">{c.purpose}</div>
                      </td>
                      <td>{c.fundName}</td>
                      <td>
                        {formatDate(c.startDate)} – {formatDate(c.endDate)}
                      </td>
                      <td className="text-right">{c.apartmentCount}</td>
                      <td className="text-right">{c.donationCount}</td>
                      <td className="text-right fw-bold">{formatMoney(c.totalAmount)}</td>
                      <td>
                        <StatusBadge value={state.value} label={state.label} />
                      </td>
                      <td>
                        <div className="actions">
                          <button type="button" className={`btn btn-sm ${c.id === current?.id ? 'btn-primary' : 'btn-secondary'}`} aria-pressed={c.id === current?.id} onClick={() => setSelectedId(c.id)}>
                            Chi tiết
                          </button>
                          {isAdmin && (
                            <button type="button" className="btn btn-secondary btn-sm" onClick={() => openCampaign(c)}>
                              Sửa
                            </button>
                          )}
                          {isAdmin && c.donationCount === 0 && (
                            <button type="button" className="btn btn-danger btn-sm" onClick={() => removeCampaign(c)}>
                              Xóa
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  )
                })}
              </tbody>
            </table>
          </div>
        </DataState>
      </div>

      {current && (
        <div className="card">
          <div className="quick-filters">
            <strong>{current.name}</strong>
            <button type="button" className={`quick-filter ${view === 'list' ? 'active' : ''}`} onClick={() => setView('list')}>
              Từng lần đóng
            </button>
            <button type="button" className={`quick-filter ${view === 'apartment' ? 'active' : ''}`} onClick={() => setView('apartment')}>
              Tổng hợp theo hộ
            </button>
            <div className="btn-group" style={{ marginLeft: 'auto' }}>
              <button type="button" className="btn btn-secondary btn-sm" onClick={handleExport} disabled={rows.length === 0}>
                ⬇ Xuất CSV
              </button>
              <button
                type="button"
                className="btn btn-primary btn-sm"
                disabled={current.isClosed || isoDatePart(current.startDate) > todayInput()}
                onClick={() => {
                  setDonationError(undefined)
                  setDonation({
                    apartmentId: null,
                    amount: '',
                    donatedOn: isoDatePart(current.endDate) < todayInput() ? isoDatePart(current.endDate) : todayInput(),
                    paymentMethod: PAYMENT_METHODS[0],
                    note: '',
                  })
                }}
              >
                + Ghi nhận đóng góp
              </button>
            </div>
          </div>

          <DataState loading={donations.loading} error={donations.error} empty={rows.length === 0} emptyText="Chưa có hộ nào đóng góp." onRetry={donations.reload}>
            <div className="table-wrap">
              {view === 'list' ? (
                <table>
                  <thead>
                    <tr>
                      <th>Mã phiếu</th>
                      <th>Ngày</th>
                      <th>Căn hộ</th>
                      <th>Chủ hộ</th>
                      <th className="text-right">Số tiền</th>
                      <th>Hình thức</th>
                      <th>Ghi chú</th>
                      <th>Người thu</th>
                    </tr>
                  </thead>
                  <tbody>
                    {rows.map((d) => (
                      <tr key={d.id}>
                        <td className="fw-bold">{d.receiptNumber}</td>
                        <td>{formatDate(d.donatedOn)}</td>
                        <td>{d.apartmentCode}</td>
                        <td>{d.headOfHousehold ?? '—'}</td>
                        <td className="text-right fw-bold">{formatMoney(d.amount)}</td>
                        <td>{d.paymentMethod}</td>
                        <td className="wrap text-muted">{d.note ?? '—'}</td>
                        <td>{d.receivedBy}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              ) : (
                <table>
                  <thead>
                    <tr>
                      <th>Căn hộ</th>
                      <th>Chủ hộ</th>
                      <th className="text-right">Số lần</th>
                      <th className="text-right">Tổng tiền</th>
                    </tr>
                  </thead>
                  <tbody>
                    {groups.map((g) => (
                      <tr key={g.apartmentCode}>
                        <td className="fw-bold">{g.apartmentCode}</td>
                        <td>{g.head || '—'}</td>
                        <td className="text-right">{g.count}</td>
                        <td className="text-right fw-bold">{formatMoney(g.total)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>
          </DataState>
        </div>
      )}

      <Modal
        open={Boolean(form)}
        title={editing ? 'Sửa đợt quyên góp' : 'Mở đợt quyên góp'}
        onClose={() => !saving && setForm(null)}
        footer={
          <>
            <button type="button" className="btn btn-secondary" onClick={() => setForm(null)} disabled={saving}>
              Hủy
            </button>
            <button type="submit" form="campaign-form" className="btn btn-primary" disabled={saving}>
              {saving ? 'Đang lưu…' : 'Lưu'}
            </button>
          </>
        }
      >
        {form && (
          <>
            <Feedback error={formError} />
            <form id="campaign-form" className="form-grid" onSubmit={saveCampaign} noValidate>
              <div className="field span-2">
                <label htmlFor="c-name">Tên đợt *</label>
                <input id="c-name" maxLength={200} value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} placeholder="VD: Ủng hộ đồng bào vùng lũ" autoFocus />
              </div>
              <div className="field span-2">
                <label htmlFor="c-fund">Quỹ *</label>
                <select id="c-fund" value={form.feeCategoryId} onChange={(e) => setForm({ ...form, feeCategoryId: e.target.value })}>
                  <option value="">— Chọn —</option>
                  {fundOptions.map((c) => (
                    <option key={c.id} value={c.id}>
                      {c.name}
                    </option>
                  ))}
                  {editing && !fundOptions.some((c) => c.id === editing.feeCategoryId) && <option value={editing.feeCategoryId}>{editing.fundName}</option>}
                </select>
              </div>
              <div className="field span-2">
                <label htmlFor="c-purpose">Mục đích *</label>
                <textarea id="c-purpose" maxLength={1000} value={form.purpose} onChange={(e) => setForm({ ...form, purpose: e.target.value })} />
              </div>
              <div className="field">
                <label htmlFor="c-start">Từ ngày *</label>
                <input id="c-start" type="date" value={form.startDate} onChange={(e) => setForm({ ...form, startDate: e.target.value })} />
              </div>
              <div className="field">
                <label htmlFor="c-end">Đến ngày *</label>
                <input id="c-end" type="date" value={form.endDate} onChange={(e) => setForm({ ...form, endDate: e.target.value })} />
              </div>
              {editing && (
                <label className="check span-2">
                  <input type="checkbox" checked={form.isClosed} onChange={(e) => setForm({ ...form, isClosed: e.target.checked })} />
                  Kết thúc đợt (không nhận thêm đóng góp)
                </label>
              )}
            </form>
          </>
        )}
      </Modal>

      <Modal
        open={Boolean(donation)}
        title="Ghi nhận đóng góp"
        onClose={() => setDonation(null)}
        footer={
          <>
            <button type="button" className="btn btn-secondary" onClick={() => setDonation(null)}>
              Hủy
            </button>
            <button type="submit" form="donation-form" className="btn btn-primary">
              Tiếp tục
            </button>
          </>
        }
      >
        {donation && current && (
          <>
            <Feedback error={donationError} />
            <form id="donation-form" className="form-grid" onSubmit={saveDonation} noValidate>
              <AsyncCombobox kind="apartments" label="Căn hộ" required value={donation.apartmentId} onChange={(i) => setDonation({ ...donation, apartmentId: i?.id ?? null })} />
              <div className="field">
                <label htmlFor="d-amount">Số tiền (VNĐ) *</label>
                <input id="d-amount" type="number" min={1} value={donation.amount} onChange={(e) => setDonation({ ...donation, amount: e.target.value })} />
                <span className="hint">{formatMoney(Number(donation.amount) || 0)}</span>
              </div>
              <div className="field">
                <label htmlFor="d-date">Ngày đóng góp *</label>
                <input
                  id="d-date"
                  type="date"
                  min={isoDatePart(current.startDate)}
                  max={isoDatePart(current.endDate) < todayInput() ? isoDatePart(current.endDate) : todayInput()}
                  value={donation.donatedOn}
                  onChange={(e) => setDonation({ ...donation, donatedOn: e.target.value })}
                />
              </div>
              <div className="field">
                <label htmlFor="d-method">Hình thức *</label>
                <select id="d-method" value={donation.paymentMethod} onChange={(e) => setDonation({ ...donation, paymentMethod: e.target.value })}>
                  {PAYMENT_METHODS.map((m) => (
                    <option key={m}>{m}</option>
                  ))}
                </select>
              </div>
              <div className="field span-2">
                <label htmlFor="d-note">Ghi chú</label>
                <input id="d-note" maxLength={500} value={donation.note} onChange={(e) => setDonation({ ...donation, note: e.target.value })} />
              </div>
            </form>
          </>
        )}
      </Modal>
    </>
  )
}
