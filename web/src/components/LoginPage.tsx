import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { login } from '../api'

export function LoginPage() {
  const queryClient = useQueryClient()
  const [userName, setUserName] = useState('')
  const [password, setPassword] = useState('')

  const signIn = useMutation({
    mutationFn: () => login(userName, password),
    onSuccess: (me) => {
      setPassword('')
      queryClient.setQueryData(['me'], me)
    },
  })

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault()
    signIn.mutate()
  }

  return (
    <section className="panel auth-panel">
      <h2>ログイン</h2>
      <form onSubmit={handleSubmit} className="stack">
        <label>
          ユーザー名
          <input
            value={userName}
            onChange={(e) => setUserName(e.target.value)}
            autoComplete="username"
            autoCapitalize="none"
            required
            autoFocus
          />
        </label>
        <label>
          パスワード
          <input
            type="password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            autoComplete="current-password"
            required
          />
        </label>
        {signIn.error && <p className="error">{signIn.error.message}</p>}
        <button type="submit" disabled={signIn.isPending}>
          {signIn.isPending ? 'ログイン中…' : 'ログイン'}
        </button>
      </form>
      <p className="muted small-note">
        初めて起動したときの管理者の仮パスワードは、<code>docker compose logs api</code> で確認できます。
      </p>
    </section>
  )
}
