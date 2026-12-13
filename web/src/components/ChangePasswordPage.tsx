import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { changePassword } from '../api'
import { MIN_PASSWORD_LENGTH } from '../auth'

type Props = {
  /** 仮のパスワードのままなので、変更しないと先に進めない */
  forced?: boolean
  onDone?: () => void
}

export function ChangePasswordPage({ forced = false, onDone }: Props) {
  const queryClient = useQueryClient()
  const [current, setCurrent] = useState('')
  const [next, setNext] = useState('')
  const [confirm, setConfirm] = useState('')

  const change = useMutation({
    mutationFn: () => changePassword(current, next),
    onSuccess: (me) => {
      setCurrent('')
      setNext('')
      setConfirm('')
      queryClient.setQueryData(['me'], me)
      onDone?.()
    },
  })

  const problem =
    next.length > 0 && next.length < MIN_PASSWORD_LENGTH
      ? `${MIN_PASSWORD_LENGTH}文字以上にしてください`
      : confirm.length > 0 && next !== confirm
        ? '確認用のパスワードが一致しません'
        : null

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault()
    if (problem || next !== confirm) return
    change.mutate()
  }

  return (
    <section className="panel auth-panel">
      <h2>パスワード変更</h2>
      {forced && (
        <p className="notice">
          仮のパスワードでログインしています。続けるには、自分だけが知っているパスワードに変更してください。
        </p>
      )}
      <form onSubmit={handleSubmit} className="stack">
        <label>
          今のパスワード
          <input
            type="password"
            value={current}
            onChange={(e) => setCurrent(e.target.value)}
            autoComplete="current-password"
            required
          />
        </label>
        <label>
          新しいパスワード（{MIN_PASSWORD_LENGTH}文字以上。ユーザー名を含めない）
          <input
            type="password"
            value={next}
            onChange={(e) => setNext(e.target.value)}
            autoComplete="new-password"
            required
          />
        </label>
        <label>
          新しいパスワード（確認）
          <input
            type="password"
            value={confirm}
            onChange={(e) => setConfirm(e.target.value)}
            autoComplete="new-password"
            required
          />
        </label>
        {problem && <p className="error">{problem}</p>}
        {change.error && <p className="error">{change.error.message}</p>}
        <button type="submit" disabled={change.isPending || problem !== null}>
          {change.isPending ? '変更中…' : '変更する'}
        </button>
      </form>
      {!forced && (
        <p className="muted small-note">変更すると、ほかの端末やブラウザでのログインは解除されます。</p>
      )}
    </section>
  )
}
