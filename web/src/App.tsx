import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { fetchMe, logout } from './api'
import { canManageUsers, canViewAuditLogs, canViewPatients, endSession, roleLabels, type Me } from './auth'
import { AuditLogPage } from './components/AuditLogPage'
import { ChangePasswordPage } from './components/ChangePasswordPage'
import { ExtractPage } from './components/ExtractPage'
import { LoginPage } from './components/LoginPage'
import { UsersPage } from './components/UsersPage'

type View = 'extract' | 'users' | 'audit' | 'password'

export default function App() {
  const me = useQuery({ queryKey: ['me'], queryFn: fetchMe, staleTime: Infinity, retry: false })

  if (me.isPending) return <Shell>{<p className="muted">読み込み中…</p>}</Shell>
  if (me.error) return <Shell>{<p className="error">{me.error.message}</p>}</Shell>

  // ログインしていなければログイン画面
  if (me.data === null) {
    return (
      <Shell>
        <LoginPage />
      </Shell>
    )
  }

  // 仮のパスワードのままなら、まず変更してもらう（API もこの状態ではほかの操作を受け付けない）
  if (me.data.mustChangePassword) {
    return (
      <Shell me={me.data}>
        <ChangePasswordPage forced />
      </Shell>
    )
  }

  return <SignedInApp me={me.data} />
}

function SignedInApp({ me }: { me: Me }) {
  const [view, setView] = useState<View>('extract')

  return (
    <Shell me={me} view={view} onNavigate={setView}>
      {/* 抽出画面は、ほかの画面を開いている間も条件を覚えておけるよう、隠すだけにする */}
      <div hidden={view !== 'extract'}>
        <ExtractPage canViewPatients={canViewPatients(me.role)} />
      </div>
      {view === 'users' && canManageUsers(me.role) && <UsersPage me={me} />}
      {view === 'audit' && canViewAuditLogs(me.role) && <AuditLogPage />}
      {view === 'password' && <ChangePasswordPage onDone={() => setView('extract')} />}
    </Shell>
  )
}

function Shell({
  me,
  view,
  onNavigate,
  children,
}: {
  me?: Me
  view?: View
  onNavigate?: (view: View) => void
  children: React.ReactNode
}) {
  const queryClient = useQueryClient()
  const signOut = useMutation({
    mutationFn: logout,
    onSettled: () => endSession(queryClient),
  })

  return (
    <div className="app">
      <header className="app-header">
        <div>
          <h1>ClinQuery</h1>
          <p>臨床データ抽出・集計ツール（架空データ：Synthea）</p>
        </div>

        {me && (
          <div className="account">
            {onNavigate && (
              <nav className="nav">
                <button type="button" aria-current={view === 'extract'} onClick={() => onNavigate('extract')}>
                  抽出・集計
                </button>
                {canManageUsers(me.role) && (
                  <button type="button" aria-current={view === 'users'} onClick={() => onNavigate('users')}>
                    利用者の管理
                  </button>
                )}
                {canViewAuditLogs(me.role) && (
                  <button type="button" aria-current={view === 'audit'} onClick={() => onNavigate('audit')}>
                    監査ログ
                  </button>
                )}
                <button type="button" aria-current={view === 'password'} onClick={() => onNavigate('password')}>
                  パスワード変更
                </button>
              </nav>
            )}
            <span className="who">
              {me.displayName}
              <span className="role-badge">{roleLabels[me.role]}</span>
            </span>
            <button type="button" className="secondary small" onClick={() => signOut.mutate()} disabled={signOut.isPending}>
              ログアウト
            </button>
          </div>
        )}
      </header>

      <main>{children}</main>
    </div>
  )
}
