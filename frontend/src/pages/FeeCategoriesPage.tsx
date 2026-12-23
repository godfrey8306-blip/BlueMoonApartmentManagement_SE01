/**
 * FeeCategoriesPage.tsx — Route: /fee-categories (C1, PBI-006 → PBI-010)
 * Danh mục khoản thu: phí dịch vụ, phí quản lý, gửi xe, thu hộ, quỹ tự nguyện.
 * Đổi giá không ghi đè: thêm một mức giá có ngày áp dụng, giá cũ còn trong lịch sử.
 */
import { useState, type FormEvent } from 'react'
import { PageHeader } from '../components/PageHeader'
import { DataState } from '../components/DataState'
import { Modal } from '../components/Modal'
import { StatusBadge } from '../components/StatusBadge'
import { Feedback } from '../components/Feedback'
import { useAsync, useDebounced } from '../hooks/useAsync'
import { useUI } from '../context/UIContext'
import { feeCategoriesApi } from '../lib/services'
import { errorMessage } from '../lib/errors'
import { CALCULATION_METHODS, dateInputToIso, formatDate, formatDateTime, formatMoney, label, todayInput } from '../lib/format'
import type { FeeCategory } from '../types/models'

/** Cách tính không dùng đơn giá: số tiền theo hóa đơn hoặc tùy tâm. */
const hasPrice = (method: string) => method !== 'ProviderBill' && method !== 'Voluntary'
const firstOfMonth = () => `${todayInput().slice(0, 8)}01`

interface FormState {
  code: string
  name: string
  description: string
  unit: string
  unitPrice: string
  effectiveFrom: string
  calculationMethod: string
  isActive: boolean
}
const EMPTY: FormState = {
  code: '',
  name: '',
  description: '',
  unit: '',
  unitPrice: '0',
  effectiveFrom: '',
  calculationMethod: 'Fixed',
  isActive: true,
}

export function FeeCategoriesPage() {
  const { toast, confirm } = useUI()
  const [name, setName] = useState('')
  const [isActive, setIsActive] = useState('')
  const [kind, setKind] = useState('')
  const debouncedName = useDebounced(name)

  const { data, loading, error, reload } = useAsync(
    () =>
      feeCategoriesApi.list({
        name: debouncedName.trim() || undefined,
        isActive: isActive === '' ? undefined : isActive === 'true',
      }),
    [debouncedName, isActive],
  )
  const rows = (data ?? []).filter((c) => !kind || (kind === 'mandatory' ? c.isMandatory : !c.isMandatory))

  const [editing, setEditing] = useState<FeeCategory | null>(null)
  const [open, setOpen] = useState(false)
  const [form, setForm] = useState<FormState>(EMPTY)
  const [formError, setFormError] = useState<string>()
  const [saving, setSaving] = useState(false)

  function openCreate() {
    setEditing(null)
    setForm({ ...EMPTY, effectiveFrom: firstOfMonth() })
    setFormError(undefined)
    setOpen(true)
  }

  function openEdit(c: FeeCategory) {
    setEditing(c)
    setForm({
      code: c.code,
      name: c.name,
      description: c.description ?? '',
      unit: c.unit,
      unitPrice: String(c.unitPrice),
      effectiveFrom: firstOfMonth(),
      calculationMethod: c.calculationMethod,
      isActive: c.isActive,
    })
    setFormError(undefined)
    setOpen(true)
  }

  async function handleSubmit(e: FormEvent) {
    e.preventDefault()
    const priced = hasPrice(form.calculationMethod)
    const unitPrice = priced ? Number(form.unitPrice) : 0
    const priceChanged = editing && editing.unitPrice !== unitPrice
    const payload = {
      code: form.code.trim().toUpperCase(),
      name: form.name.trim(),
      description: form.description.trim() || null,
      unit: form.unit.trim(),
      unitPrice,
      // Chỉ gửi ngày áp dụng khi thật sự có mức giá mới
      effectiveFrom: !editing || priceChanged ? dateInputToIso(form.effectiveFrom) : null,
      calculationMethod: form.calculationMethod,
      isMandatory: form.calculationMethod !== 'Voluntary',
    }
    if (!/^[A-Z0-9_-]{2,20}$/.test(payload.code)) return setFormError('Mã khoản thu gồm 2–20 chữ không dấu, số, gạch ngang hoặc gạch dưới.')
    if (!payload.name) return setFormError('Vui lòng nhập tên khoản thu.')
    if (payload.name.length > 100) return setFormError('Tên khoản thu tối đa 100 ký tự.')
    if (!payload.unit) return setFormError('Vui lòng nhập đơn vị tính.')
    if (priced && (form.unitPrice.trim() === '' || Number.isNaN(unitPrice))) return setFormError('Đơn giá không hợp lệ.')
    if (unitPrice < 0) return setFormError('Đơn giá không được âm.')
    if (priced && !form.effectiveFrom) return setFormError('Vui lòng chọn ngày áp dụng đơn giá.')
    const dup = (data ?? []).some((c) => c.id !== editing?.id && c.name.toLowerCase() === payload.name.toLowerCase())
    if (dup) return setFormError('Tên khoản thu đã tồn tại.')
    setFormError(undefined)

    // Thao tác nhạy cảm: tạo khoản thu mới / đổi đơn giá → xác nhận lại
    const deactivating = editing && editing.isActive && !form.isActive
    if (!editing || priceChanged || deactivating) {
      const ok = await confirm(
        editing ? `Lưu thay đổi cho khoản thu "${payload.name}"?` : `Tạo khoản thu mới "${payload.name}"?`,
        {
          title: editing ? 'Xác nhận cập nhật khoản thu' : 'Xác nhận tạo khoản thu',
          confirmText: editing ? 'Lưu thay đổi' : 'Tạo khoản thu',
          details: [
            ['Mã · tên khoản thu', `${payload.code} · ${payload.name}`],
            ...(priced && (!editing || priceChanged) ? ([['Áp dụng từ', formatDate(form.effectiveFrom)]] as [string, string][]) : []),
            [
              'Đơn giá',
              !priced ? 'Không dùng đơn giá' : priceChanged ? `${formatMoney(editing!.unitPrice)} → ${formatMoney(payload.unitPrice)} / ${payload.unit}` : `${formatMoney(payload.unitPrice)} / ${payload.unit}`,
            ],
            ['Cách tính', label(CALCULATION_METHODS, payload.calculationMethod)],
            ['Phân loại', payload.isMandatory ? 'Bắt buộc' : 'Tự nguyện'],
            ...(deactivating ? ([['Trạng thái', 'Ngừng áp dụng']] as [string, string][]) : []),
          ],
          warning: priceChanged
            ? 'Đơn giá mới dùng cho các kỳ thu bắt đầu từ ngày áp dụng; các khoản đã lập giữ nguyên. Ban quản trị và kế toán khác sẽ nhận được thông báo.'
            : editing
              ? undefined
              : payload.isMandatory
                ? 'Khoản thu bắt buộc sẽ được dùng để lập danh sách phải thu trong các đợt thu.'
                : undefined,
        },
      )
      if (!ok) return
    }

    setSaving(true)
    try {
      if (editing) {
        await feeCategoriesApi.update(editing.id, { ...payload, isActive: form.isActive })
        toast.success(`Đã cập nhật khoản thu "${payload.name}".`)
      } else {
        await feeCategoriesApi.create(payload)
        toast.success(`Đã tạo khoản thu "${payload.name}".`)
      }
      setOpen(false)
      reload()
    } catch (err) {
      setFormError(errorMessage(err))
    } finally {
      setSaving(false)
    }
  }

  async function handleDeactivate(c: FeeCategory) {
    const ok = await confirm(`Ngừng áp dụng khoản thu "${c.name}"?`, {
      title: 'Ngừng áp dụng khoản thu',
      confirmText: 'Ngừng áp dụng',
      danger: true,
      details: [
        ['Khoản thu', c.name],
        ['Đơn giá', `${formatMoney(c.unitPrice)} / ${c.unit}`],
      ],
      warning: 'Khoản thu sẽ không dùng được khi lập danh sách phải thu mới. Các khoản đã lập vẫn giữ nguyên và vẫn thu được.',
      onConfirm: () => feeCategoriesApi.deactivate(c.id),
    })
    if (!ok) return
    toast.success(`Đã ngừng áp dụng "${c.name}".`)
    reload()
  }

  async function handleDelete(c: FeeCategory) {
    const ok = await confirm(`Xóa vĩnh viễn khoản thu "${c.name}"?`, {
      title: 'Xóa khoản thu',
      danger: true,
      confirmText: 'Xóa vĩnh viễn',
      requireText: 'XOA',
      warning: 'Chỉ xóa được khoản thu chưa từng được lập cho căn hộ nào. Nếu đã dùng, hãy "Ngừng áp dụng".',
      onConfirm: () => feeCategoriesApi.remove(c.id),
    })
    if (!ok) return
    toast.success(`Đã xóa "${c.name}".`)
    reload()
  }

  return (
    <>
      <PageHeader
        title="Danh mục Khoản thu"
        description="Khai báo phí dịch vụ, quản lý, gửi xe, khoản thu hộ và các quỹ đóng góp tự nguyện."
        action={
          <button type="button" className="btn btn-primary" onClick={openCreate}>
            + Thêm khoản thu
          </button>
        }
      />

      <div className="card">
        <div className="toolbar">
          <div className="field field-grow">
            <label htmlFor="fc-name">Mã / tên khoản thu</label>
            <input id="fc-name" value={name} onChange={(e) => setName(e.target.value)} placeholder="Tìm theo mã hoặc tên…" />
          </div>
          <div className="field">
            <label htmlFor="fc-kind">Loại</label>
            <select id="fc-kind" value={kind} onChange={(e) => setKind(e.target.value)}>
              <option value="">Tất cả</option>
              <option value="mandatory">Bắt buộc</option>
              <option value="voluntary">Tự nguyện</option>
            </select>
          </div>
          <div className="field">
            <label htmlFor="fc-active">Trạng thái</label>
            <select id="fc-active" value={isActive} onChange={(e) => setIsActive(e.target.value)}>
              <option value="">Tất cả</option>
              <option value="true">Đang áp dụng</option>
              <option value="false">Ngừng áp dụng</option>
            </select>
          </div>
        </div>

        <DataState
          loading={loading}
          error={error}
          empty={rows.length === 0}
          emptyText="Chưa có khoản thu nào."
          onRetry={reload}
        >
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Mã</th>
                  <th>Tên khoản thu</th>
                  <th>Mô tả</th>
                  <th>Đơn vị</th>
                  <th className="text-right">Đơn giá</th>
                  <th>Cách tính</th>
                  <th>Loại</th>
                  <th>Trạng thái</th>
                  <th className="text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((c) => (
                  <tr key={c.id}>
                    <td>{c.code}</td>
                    <td className="fw-bold">{c.name}</td>
                    <td className="wrap text-muted">{c.description || '—'}</td>
                    <td>{c.unit}</td>
                    <td className="text-right">{hasPrice(c.calculationMethod) ? formatMoney(c.unitPrice) : '—'}</td>
                    <td>{label(CALCULATION_METHODS, c.calculationMethod)}</td>
                    <td>
                      <StatusBadge
                        value={c.isMandatory ? 'mandatory' : 'voluntary'}
                        label={c.isMandatory ? 'Bắt buộc' : 'Tự nguyện'}
                        tone={c.isMandatory ? 'info' : 'muted'}
                      />
                    </td>
                    <td>
                      <StatusBadge
                        value={c.isActive ? 'Active' : 'Inactive'}
                        label={c.isActive ? 'Đang áp dụng' : 'Ngừng áp dụng'}
                      />
                    </td>
                    <td>
                      <div className="actions">
                        <button type="button" className="btn btn-secondary btn-sm" onClick={() => openEdit(c)}>
                          Sửa
                        </button>
                        {c.isActive && (
                          <button type="button" className="btn btn-ghost btn-sm" onClick={() => handleDeactivate(c)}>
                            Ngừng
                          </button>
                        )}
                        <button type="button" className="btn btn-danger btn-sm" onClick={() => handleDelete(c)}>
                          Xóa
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </DataState>
      </div>

      <Modal
        open={open}
        size="lg"
        title={editing ? `Sửa khoản thu: ${editing.name}` : 'Thêm khoản thu'}
        onClose={() => !saving && setOpen(false)}
        footer={
          <>
            <button type="button" className="btn btn-secondary" onClick={() => setOpen(false)} disabled={saving}>
              Hủy
            </button>
            <button type="submit" form="fee-category-form" className="btn btn-primary" disabled={saving}>
              {saving ? 'Đang lưu…' : 'Lưu'}
            </button>
          </>
        }
      >
        <Feedback error={formError} />
        {editing && (
          <div className="alert alert-info">
            Đơn giá mới dùng cho các kỳ thu bắt đầu từ ngày áp dụng; các khoản đã lập giữ nguyên đơn giá cũ.
          </div>
        )}
        <form id="fee-category-form" className="form-grid" onSubmit={handleSubmit} noValidate>
          <div className="field">
            <label htmlFor="f-fc-code">Mã khoản thu *</label>
            <input
              id="f-fc-code"
              maxLength={20}
              value={form.code}
              onChange={(e) => setForm({ ...form, code: e.target.value.toUpperCase() })}
              placeholder="VD: PQL"
              autoFocus
            />
          </div>
          <div className="field">
            <label htmlFor="f-fc-name">Tên khoản thu *</label>
            <input
              id="f-fc-name"
              maxLength={100}
              value={form.name}
              onChange={(e) => setForm({ ...form, name: e.target.value })}
              placeholder="VD: Phí quản lý chung cư"
            />
          </div>
          <div className="field span-2">
            <label htmlFor="f-fc-desc">Mô tả / mục đích</label>
            <textarea
              id="f-fc-desc"
              maxLength={500}
              value={form.description}
              onChange={(e) => setForm({ ...form, description: e.target.value })}
            />
          </div>
          <div className="field">
            <label htmlFor="f-fc-unit">Đơn vị tính *</label>
            <input
              id="f-fc-unit"
              list="unit-options"
              maxLength={50}
              value={form.unit}
              onChange={(e) => setForm({ ...form, unit: e.target.value })}
              placeholder="VD: m², căn hộ, người"
            />
            <datalist id="unit-options">
              <option value="m²" />
              <option value="căn hộ" />
              <option value="người" />
              <option value="xe" />
              <option value="hóa đơn" />
              <option value="tháng" />
              <option value="lần" />
            </datalist>
          </div>
          <div className="field">
            <label htmlFor="f-fc-method">Cách tính *</label>
            <select
              id="f-fc-method"
              value={form.calculationMethod}
              onChange={(e) => setForm({ ...form, calculationMethod: e.target.value })}
            >
              {Object.entries(CALCULATION_METHODS).map(([v, l]) => (
                <option key={v} value={v}>
                  {l}
                </option>
              ))}
            </select>
            <span className="hint">
              {form.calculationMethod === 'Voluntary'
                ? 'Quỹ tự nguyện: ghi nhận ở trang Đóng góp, không thành công nợ.'
                : form.calculationMethod === 'ProviderBill'
                  ? 'Số tiền lấy từ hóa đơn của nhà cung cấp, nhập ở trang Công nợ.'
                  : 'Khoản thu bắt buộc.'}
            </span>
          </div>
          {hasPrice(form.calculationMethod) && (
            <>
              <div className="field">
                <label htmlFor="f-fc-price">Đơn giá (VNĐ) *</label>
                <input
                  id="f-fc-price"
                  type="number"
                  min={0}
                  step="any"
                  value={form.unitPrice}
                  onChange={(e) => setForm({ ...form, unitPrice: e.target.value })}
                />
                <span className="hint">{formatMoney(Number(form.unitPrice) || 0)}</span>
              </div>
              <div className="field">
                <label htmlFor="f-fc-from">Áp dụng từ ngày *</label>
                <input
                  id="f-fc-from"
                  type="date"
                  value={form.effectiveFrom}
                  disabled={Boolean(editing) && Number(form.unitPrice) === editing?.unitPrice}
                  onChange={(e) => setForm({ ...form, effectiveFrom: e.target.value })}
                />
                <span className="hint">Mỗi kỳ thu dùng giá có hiệu lực vào ngày 1 của tháng đó.</span>
              </div>
            </>
          )}
          {editing && (
            <label className="check span-2">
              <input
                type="checkbox"
                checked={form.isActive}
                onChange={(e) => setForm({ ...form, isActive: e.target.checked })}
              />
              Đang áp dụng
            </label>
          )}
        </form>
        {editing && hasPrice(editing.calculationMethod) && (
          <>
            <h4>Lịch sử đơn giá</h4>
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Áp dụng từ</th>
                    <th className="text-right">Đơn giá</th>
                    <th>Người đổi</th>
                    <th>Lúc</th>
                  </tr>
                </thead>
                <tbody>
                  {editing.prices.map((p) => (
                    <tr key={`${p.effectiveFrom}-${p.createdAt}`}>
                      <td>{formatDate(p.effectiveFrom)}</td>
                      <td className="text-right">{formatMoney(p.unitPrice)}</td>
                      <td>{p.createdBy ?? '—'}</td>
                      <td>{formatDateTime(p.createdAt)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </>
        )}
      </Modal>
    </>
  )
}
