/**
 * VehiclesPage.tsx — /vehicles
 * Đăng ký xe gửi tại chung cư. Phí gửi xe hằng tháng đếm theo số xe còn gửi trong kỳ.
 * Ghi: chỉ Ban quản trị. Kế toán xem để đối chiếu.
 */
import { useState, type FormEvent } from 'react'
import { PageHeader } from '../components/PageHeader'
import { DataTable, Pagination, type Column } from '../components/DataTable'
import { BuildingFilter, FilterBar, SearchInput, SelectFilter } from '../components/Filters'
import { AsyncCombobox } from '../components/AsyncCombobox'
import { Modal } from '../components/Modal'
import { StatusBadge } from '../components/StatusBadge'
import { Feedback } from '../components/Feedback'
import { useListQuery } from '../hooks/useListQuery'
import { useUI } from '../context/UIContext'
import { useAuth } from '../context/AuthContext'
import { vehiclesApi } from '../lib/services'
import { errorMessage } from '../lib/errors'
import { VEHICLE_TYPES, dateInputToIso, formatDate, isoDatePart, label, todayInput } from '../lib/format'
import type { Vehicle, VehicleType } from '../types/models'

const FILTERS = ['q', 'vehicleType', 'building', 'active'] as const

interface FormState {
  apartmentId: number | null
  residentId: number | null
  vehicleType: VehicleType
  licensePlate: string
  startDate: string
  endDate: string
}

export function VehiclesPage() {
  const { toast, confirm } = useUI()
  const { isAdmin } = useAuth()
  const list = useListQuery(FILTERS, (p) => vehiclesApi.list(p))
  const { filters, setFilter } = list

  const [editing, setEditing] = useState<Vehicle | null>(null)
  const [form, setForm] = useState<FormState | null>(null)
  const [formError, setFormError] = useState<string>()
  const [saving, setSaving] = useState(false)

  function openForm(v: Vehicle | null) {
    setEditing(v)
    setFormError(undefined)
    setForm({
      apartmentId: v?.apartmentId ?? null,
      residentId: v?.residentId ?? null,
      vehicleType: v?.vehicleType ?? 'Motorbike',
      licensePlate: v?.licensePlate ?? '',
      startDate: v ? isoDatePart(v.startDate) : todayInput(),
      endDate: isoDatePart(v?.endDate),
    })
  }

  async function handleSubmit(e: FormEvent) {
    e.preventDefault()
    if (!form) return
    if (!form.apartmentId) return setFormError('Vui lòng chọn căn hộ.')
    if (!form.licensePlate.trim()) return setFormError('Vui lòng nhập biển số.')
    if (!form.startDate) return setFormError('Vui lòng chọn ngày bắt đầu gửi.')
    if (form.endDate && form.endDate < form.startDate) return setFormError('Ngày ngừng gửi không được trước ngày bắt đầu.')

    const payload = {
      apartmentId: form.apartmentId,
      residentId: form.residentId,
      vehicleType: form.vehicleType,
      licensePlate: form.licensePlate.trim(),
      startDate: dateInputToIso(form.startDate)!,
      endDate: dateInputToIso(form.endDate),
    }
    setSaving(true)
    setFormError(undefined)
    try {
      if (editing) await vehiclesApi.update(editing.id, payload)
      else await vehiclesApi.create(payload)
      toast.success(editing ? 'Đã cập nhật thông tin xe.' : 'Đã đăng ký xe.')
      setForm(null)
      list.reload()
    } catch (err) {
      setFormError(errorMessage(err))
    } finally {
      setSaving(false)
    }
  }

  async function handleDelete(v: Vehicle) {
    const ok = await confirm(`Xóa đăng ký xe ${v.licensePlate}?`, {
      title: 'Xóa đăng ký xe',
      danger: true,
      confirmText: 'Xóa',
      details: [
        ['Căn hộ', v.apartmentCode],
        ['Loại xe', label(VEHICLE_TYPES, v.vehicleType)],
      ],
      warning: 'Chỉ xóa khi đăng ký nhầm. Nếu cư dân ngừng gửi, hãy sửa và nhập ngày ngừng gửi để giữ lịch sử.',
      onConfirm: () => vehiclesApi.remove(v.id),
    })
    if (!ok) return
    toast.success(`Đã xóa đăng ký xe ${v.licensePlate}.`)
    list.reload()
  }

  const columns: Column<Vehicle>[] = [
    { key: 'plate', header: 'Biển số', sortKey: 'plate', render: (v) => <span className="fw-bold">{v.licensePlate}</span> },
    { key: 'type', header: 'Loại xe', sortKey: 'type', render: (v) => label(VEHICLE_TYPES, v.vehicleType) },
    { key: 'apt', header: 'Căn hộ', sortKey: 'apartment', render: (v) => v.apartmentCode },
    { key: 'owner', header: 'Chủ xe', render: (v) => v.residentFullName ?? <span className="text-muted">—</span> },
    { key: 'start', header: 'Gửi từ ngày', sortKey: 'start', render: (v) => formatDate(v.startDate) },
    { key: 'end', header: 'Gửi đến hết ngày', render: (v) => formatDate(v.endDate) },
    {
      key: 'status',
      header: 'Trạng thái',
      render: (v) => {
        const today = todayInput()
        if (v.endDate && isoDatePart(v.endDate) < today) return <StatusBadge value="Inactive" label="Đã ngừng gửi" />
        if (isoDatePart(v.startDate) > today) return <StatusBadge value="pending" label="Chưa đến ngày gửi" tone="info" />
        return <StatusBadge value="Active" label="Đang gửi" />
      },
    },
  ]
  if (isAdmin)
    columns.push({
      key: 'actions',
      header: '',
      align: 'right',
      render: (v) => (
        <div className="actions">
          <button type="button" className="btn btn-secondary btn-sm" onClick={() => openForm(v)}>
            Sửa
          </button>
          <button type="button" className="btn btn-danger btn-sm" onClick={() => handleDelete(v)}>
            Xóa
          </button>
        </div>
      ),
    })

  return (
    <>
      <PageHeader
        title="Phương tiện gửi xe"
        description="Xe máy, ô tô đăng ký gửi theo căn hộ; là căn cứ tính phí gửi xe hằng tháng."
        action={
          isAdmin && (
            <button type="button" className="btn btn-primary" onClick={() => openForm(null)}>
              + Đăng ký xe
            </button>
          )
        }
      />

      <div className="card">
        <FilterBar activeCount={list.activeFilterCount} onClear={list.clearFilters}>
          <SearchInput id="veh-q" label="Biển số / mã căn hộ" value={filters.q} onChange={(v) => setFilter('q', v)} placeholder="VD: 30A-123.45, A-0101…" />
          <SelectFilter
            id="veh-type"
            label="Loại xe"
            value={filters.vehicleType}
            onChange={(v) => setFilter('vehicleType', v)}
            options={Object.entries(VEHICLE_TYPES).map(([value, l]) => ({ value, label: l }))}
          />
          <BuildingFilter value={filters.building} onChange={(v) => setFilter('building', v)} />
          <SelectFilter
            id="veh-active"
            label="Trạng thái"
            value={filters.active}
            onChange={(v) => setFilter('active', v)}
            options={[
              { value: 'true', label: 'Đang gửi' },
              { value: 'false', label: 'Đã ngừng gửi' },
            ]}
          />
        </FilterBar>

        <DataTable
          columns={columns}
          rows={list.data?.items}
          rowKey={(v) => v.id}
          loading={list.loading}
          error={list.error}
          onRetry={list.reload}
          sort={list.sort}
          onSort={list.setSort}
          emptyText={list.activeFilterCount ? 'Không có xe phù hợp với bộ lọc.' : 'Chưa có xe nào được đăng ký.'}
        />
        {list.data && <Pagination page={list.page} pageSize={list.pageSize} total={list.data.total} onPage={list.setPage} onPageSize={list.setPageSize} />}
      </div>

      <Modal
        open={Boolean(form)}
        title={editing ? `Sửa xe ${editing.licensePlate}` : 'Đăng ký xe'}
        onClose={() => !saving && setForm(null)}
        footer={
          <>
            <button type="button" className="btn btn-secondary" onClick={() => setForm(null)} disabled={saving}>
              Hủy
            </button>
            <button type="submit" form="vehicle-form" className="btn btn-primary" disabled={saving}>
              {saving ? 'Đang lưu…' : 'Lưu'}
            </button>
          </>
        }
      >
        {form && (
          <>
            <Feedback error={formError} />
            <form id="vehicle-form" className="form-grid" onSubmit={handleSubmit} noValidate>
              <AsyncCombobox
                kind="apartments"
                label="Căn hộ"
                required
                value={form.apartmentId}
                initialLabel={editing?.apartmentCode}
                onChange={(i) => setForm({ ...form, apartmentId: i?.id ?? null, residentId: null })}
              />
              <AsyncCombobox
                kind="residents"
                label="Chủ xe (không bắt buộc)"
                value={form.residentId}
                initialLabel={editing?.residentId === form.residentId ? (editing?.residentFullName ?? undefined) : undefined}
                params={{ apartmentId: form.apartmentId }}
                disabled={!form.apartmentId}
                onChange={(i) => setForm({ ...form, residentId: i?.id ?? null })}
              />
              <div className="field">
                <label htmlFor="v-type">Loại xe *</label>
                <select id="v-type" value={form.vehicleType} onChange={(e) => setForm({ ...form, vehicleType: e.target.value as VehicleType })}>
                  {Object.entries(VEHICLE_TYPES).map(([v, l]) => (
                    <option key={v} value={v}>
                      {l}
                    </option>
                  ))}
                </select>
              </div>
              <div className="field">
                <label htmlFor="v-plate">Biển số *</label>
                <input id="v-plate" maxLength={20} value={form.licensePlate} onChange={(e) => setForm({ ...form, licensePlate: e.target.value })} placeholder="VD: 30A-123.45" />
              </div>
              <div className="field">
                <label htmlFor="v-start">Gửi từ ngày *</label>
                <input id="v-start" type="date" value={form.startDate} onChange={(e) => setForm({ ...form, startDate: e.target.value })} />
              </div>
              <div className="field">
                <label htmlFor="v-end">Gửi đến hết ngày</label>
                <input id="v-end" type="date" value={form.endDate} onChange={(e) => setForm({ ...form, endDate: e.target.value })} />
                <span className="hint">Bỏ trống nếu đang gửi.</span>
              </div>
            </form>
          </>
        )}
      </Modal>
    </>
  )
}
