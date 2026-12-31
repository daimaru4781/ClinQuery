import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api'
import type { Criterion } from '../criteria'
import { createTemplate, updateTemplate, type CriteriaTemplate } from '../templates'

type Props = {
  open: boolean
  criteria: Criterion                    // toCriterion で変換した今の条件
  loaded: CriteriaTemplate | null        // 読み込み中のテンプレート（なければ null）
  onClose: () => void
  onSaved: (template: CriteriaTemplate) => void
}

export function TemplateSaveDialog({ open, criteria, loaded, onClose, onSaved }: Props) {
  const dialogRef = useRef<HTMLDialogElement>(null)
  const queryClient = useQueryClient()
  //const canOverwrite = loaded?.canEdit ?? false
  const canOverwrite = false // PUT の API を作ったら loaded?.canEdit ?? false に戻す

  const [mode, setMode] = useState<'overwrite' | 'new'>(canOverwrite ? 'overwrite' : 'new')
  const [name, setName] = useState(loaded?.name ?? '')
  const [description, setDescription] = useState(loaded?.description ?? '')
  const [isShared, setIsShared] = useState(loaded?.isShared ?? false)

  // open が変わったら、ダイアログを開く・閉じる
  useEffect(() => {
    const dialog = dialogRef.current
    if (!dialog) return
    if (open && !dialog.open) dialog.showModal()
    if (!open && dialog.open) dialog.close()
  }, [open])

  const save = useMutation({
    mutationFn: () => {
      const body = { name: name.trim(), description: description.trim(), isShared, criteria }
      return mode === 'overwrite' && loaded
        ? updateTemplate(loaded.id, { ...body, version: loaded.version })
        : createTemplate(body)
    },
    onSuccess: (template) => {
      queryClient.invalidateQueries({ queryKey: ['criteria-templates'] })
      onSaved(template)
      onClose()
    },
  })

  // 入力前のチェック（API でも同じチェックをする）
  const problem =
    name.trim().length === 0 || name.trim().length > 50
      ? 'テンプレート名は1〜50文字で入力してください。'
      : description.length > 200
        ? '説明は200文字以内で入力してください。'
        : null

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault()
    save.mutate()
  }

  return (
    <dialog ref={dialogRef} className="template-dialog" onClose={onClose}>
      <form onSubmit={handleSubmit}>
        <h2>条件をテンプレートに保存</h2>

        {canOverwrite && (
          <div className="radio-group">
            <label className="radio">
              <input type="radio" checked={mode === 'overwrite'} onChange={() => setMode('overwrite')} />
              「{loaded!.name}」を上書き保存
            </label>
            <label className="radio">
              <input type="radio" checked={mode === 'new'} onChange={() => setMode('new')} />
              新しく保存
            </label>
          </div>
        )}

        <label>
          テンプレート名
          <input value={name} onChange={(e) => setName(e.target.value)} maxLength={50} required />
        </label>
        <label>
          説明（任意）
          <textarea value={description} onChange={(e) => setDescription(e.target.value)} maxLength={200} />
          <span className="hint">依頼元や用途など。患者を特定できることは書かないでください</span>
        </label>
        <label className="inline-check">
          <input type="checkbox" checked={isShared} onChange={(e) => setIsShared(e.target.checked)} />
          全員に共有する
        </label>

        <div className="actions">
          <button type="submit" disabled={problem !== null || save.isPending}>保存する</button>
          <button type="button" className="secondary" onClick={onClose}>やめる</button>
          {problem && <span className="hint">{problem}</span>}
          {save.error && (
            <span className="error">
              {save.error.message}
              {save.error instanceof ApiError && save.error.status === 409 && mode === 'overwrite' && '（一覧から読み込み直してください）'}
            </span>
          )}
        </div>
      </form>
    </dialog>
  )
}