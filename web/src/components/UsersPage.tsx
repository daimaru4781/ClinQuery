import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { createUser, fetchUsers, resetPassword, updateUser, type UserSummary } from '../api'
import { MIN_PASSWORD_LENGTH, roleDescriptions, roleLabels, type Me, type Role } from '../auth'

const roles: Role[] = ['viewer', 'extractor', 'admin']

const formatDateTime = (iso: string | null) =>
  iso ? new Date(iso).toLocaleString('ja-JP', { dateStyle: 'short', timeStyle: 'short' }) : '—'

export function UsersPage({ me }: { me: Me }) {
  const users = useQuery({ queryKey: ['users'], queryFn: fetchUsers })

  return (
    <>
      <section className="panel">
        <h2>利用者の管理</h2>
        <ul className="role-guide">
          {roles.map((role) => (
            <li key={role}>
              <span className="role-badge">{roleLabels[role]}</span>
              {roleDescriptions[role]}
            </li>
          ))}
        </ul>

        {users.error && <p className="error">{users.error.message}</p>}
        {users.isPending && <p className="muted">読み込み中…</p>}
        {users.data && (
          <div className="table-wrap">
            <table className="users-table">
              <thead>
                <tr>
                  <th>ユーザー名</th>
                  <th>表示名</th>
                  <th>権限</th>
                  <th>状態</th>
                  <th>最終ログイン</th>
                  <th />
                </tr>
              </thead>
              <tbody>
                {users.data.map((user) => (
                  // 保存後に一覧を読み直したとき、入力欄を新しい値で作り直すため、値をキーに含める
                  <UserRow
                    key={`${user.id}:${user.displayName}:${user.role}:${user.isActive}`}
                    user={user}
                    isSelf={user.userName === me.userName}
                  />
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      <CreateUserForm />
    </>
  )
}

function UserRow({ user, isSelf }: { user: UserSummary; isSelf: boolean }) {
  const queryClient = useQueryClient()
  const [displayName, setDisplayName] = useState(user.displayName)
  const [role, setRole] = useState<Role>(user.role)
  const [isActive, setActive] = useState(user.isActive)
  const [isResetOpen, setResetOpen] = useState(false)

  const isDirty = displayName !== user.displayName || role !== user.role || isActive !== user.isActive

  const save = useMutation({
    mutationFn: () => updateUser(user.id, { displayName, role, isActive }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: ['users'] }),
  })

  return (
    <>
      <tr className={isActive ? undefined : 'inactive'}>
        <td>
          <code>{user.userName}</code>
          {isSelf && <span className="muted">（自分）</span>}
        </td>
        <td>
          <input value={displayName} onChange={(e) => setDisplayName(e.target.value)} aria-label="表示名" />
        </td>
        <td>
          <select
            value={role}
            onChange={(e) => setRole(e.target.value as Role)}
            disabled={isSelf}
            title={isSelf ? '自分の権限は変更できません' : undefined}
            aria-label="権限"
          >
            {roles.map((r) => (
              <option key={r} value={r}>
                {roleLabels[r]}
              </option>
            ))}
          </select>
        </td>
        <td>
          <div className="status-cell">
            <label className="inline-check">
              <input type="checkbox" checked={isActive} onChange={(e) => setActive(e.target.checked)} disabled={isSelf} />
              有効
            </label>
            {user.mustChangePassword && <span className="tag">仮パスワード</span>}
            {user.lockedUntil && <span className="tag warn">ロック中（{formatDateTime(user.lockedUntil)}まで）</span>}
          </div>
        </td>
        <td>{formatDateTime(user.lastLoginAt)}</td>
        <td>
          <div className="row-actions">
            <button type="button" className="small" onClick={() => save.mutate()} disabled={!isDirty || save.isPending}>
              保存
            </button>
            <button type="button" className="secondary small" onClick={() => setResetOpen((open) => !open)}>
              パスワード再設定
            </button>
          </div>
        </td>
      </tr>
      {(save.error || isResetOpen) && (
        <tr className="row-detail">
          <td colSpan={6}>
            {save.error && <p className="error">{save.error.message}</p>}
            {isResetOpen && <ResetPasswordForm user={user} onDone={() => setResetOpen(false)} />}
          </td>
        </tr>
      )}
    </>
  )
}

function ResetPasswordForm({ user, onDone }: { user: UserSummary; onDone: () => void }) {
  const queryClient = useQueryClient()
  const [password, setPassword] = useState('')

  const reset = useMutation({
    mutationFn: () => resetPassword(user.id, password),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['users'] })
      onDone()
    },
  })

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault()
    reset.mutate()
  }

  return (
    <form className="inline-form" onSubmit={handleSubmit}>
      <span>
        <code>{user.userName}</code> の仮パスワード
      </span>
      <input
        type="text"
        value={password}
        onChange={(e) => setPassword(e.target.value)}
        placeholder={`${MIN_PASSWORD_LENGTH}文字以上`}
        autoComplete="off"
        aria-label="仮パスワード"
      />
      <button type="submit" className="small" disabled={password.length < MIN_PASSWORD_LENGTH || reset.isPending}>
        設定する
      </button>
      <span className="muted">本人に安全な方法で伝えてください。次のログインで変更を求められ、ロックも解除されます。</span>
      {reset.error && <p className="error">{reset.error.message}</p>}
    </form>
  )
}

function CreateUserForm() {
  const queryClient = useQueryClient()
  const [userName, setUserName] = useState('')
  const [displayName, setDisplayName] = useState('')
  const [role, setRole] = useState<Role>('viewer')
  const [password, setPassword] = useState('')

  const create = useMutation({
    mutationFn: () => createUser({ userName, displayName, role, password }),
    onSuccess: () => {
      setUserName('')
      setDisplayName('')
      setRole('viewer')
      setPassword('')
      queryClient.invalidateQueries({ queryKey: ['users'] })
    },
  })

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault()
    create.mutate()
  }

  return (
    <section className="panel">
      <h2>利用者を追加</h2>
      <form className="create-user" onSubmit={handleSubmit}>
        <label>
          ユーザー名
          <input
            value={userName}
            onChange={(e) => setUserName(e.target.value)}
            placeholder="yamada.taro"
            autoComplete="off"
            required
          />
          <span className="hint">半角の英小文字・数字・「. _ -」、3〜32文字</span>
        </label>
        <label>
          表示名
          <input value={displayName} onChange={(e) => setDisplayName(e.target.value)} placeholder="山田 太郎" required />
        </label>
        <label>
          権限
          <select value={role} onChange={(e) => setRole(e.target.value as Role)}>
            {roles.map((r) => (
              <option key={r} value={r}>
                {roleLabels[r]}
              </option>
            ))}
          </select>
          <span className="hint">{roleDescriptions[role]}</span>
        </label>
        <label>
          仮パスワード
          <input
            type="text"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            placeholder={`${MIN_PASSWORD_LENGTH}文字以上`}
            autoComplete="off"
            required
          />
          <span className="hint">最初のログインで変更を求められます</span>
        </label>
        <div className="actions">
          <button type="submit" disabled={create.isPending}>
            追加する
          </button>
          {create.error && <span className="error">{create.error.message}</span>}
          {create.isSuccess && <span className="muted">追加しました</span>}
        </div>
      </form>
    </section>
  )
}
