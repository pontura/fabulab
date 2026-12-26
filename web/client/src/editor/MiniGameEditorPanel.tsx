import { useCallback, useState } from 'react'
import type {
  MiniGameCommand,
  MiniGameDescription,
  MiniGamePart,
  MiniGameValues,
  PartWork,
  PartWorkKind,
  WorkAction,
} from './minigameEditor'
import { MiniGameInfo, type MiniGameInfoValues, type ThumbState } from './MiniGameInfo'
import { MiniGameSettings } from './MiniGameSettings'
import { PartSlot } from './PartSlot'
import { WorkPicker } from './WorkPicker'

export type TabId = 'parts' | 'backgrounds' | 'stories' | 'settings' | 'info'

export type SaveState = 'idle' | 'saving' | 'saved' | 'failed'

// What the picker is choosing a work for
type Picking = { part: MiniGamePart } | 'parallax'

interface Props {
  description: MiniGameDescription
  // Everything as it is now. A new object every time Unity answers
  current: MiniGameValues
  send: (command: MiniGameCommand) => void
  // null: the first one
  chosenTab: TabId | null
  onTabChange: (tab: TabId) => void
  // Changes when a work may have changed: the ones shown are read again
  worksVersion: number
  // The name and privacy, saved or not
  info: MiniGameInfoValues
  onInfoChange: (info: MiniGameInfoValues) => void
  // Taken and not saved yet, or the one that was just saved
  newThumb: string | null
  thumbState: ThumbState
  // There is something not saved
  changed: boolean
  saveState: SaveState
  // The answer of the last refresh of a work, while it is shown. null: none
  refreshNotice: string | null
}

// The tabs of the minigame editor: its characters and objects, its backgrounds, its stories and its settings
export function MiniGameEditorPanel({
  description,
  current,
  send,
  chosenTab,
  onTabChange,
  worksVersion,
  info,
  onInfoChange,
  newThumb,
  thumbState,
  changed,
  saveState,
  refreshNotice,
}: Props) {
  const { parts, backgrounds, stories, settings } = description
  const tabs: { id: TabId; label: string }[] = []
  if (parts.length > 0) tabs.push({ id: 'parts', label: 'Juego' })
  if (backgrounds.length > 0) tabs.push({ id: 'backgrounds', label: 'Fondos' })
  if (stories.length > 0) tabs.push({ id: 'stories', label: 'Historias' })
  tabs.push({ id: 'settings', label: 'Ajustes' })
  tabs.push({ id: 'info', label: 'Info' })

  const tab = chosenTab ?? tabs[0].id
  const [picking, setPicking] = useState<Picking | null>(null)
  const closePicker = useCallback(() => setPicking(null), [])

  const pick = (work: PartWork) => {
    if (picking === 'parallax') send({ type: 'addParallax', work: work.id })
    else if (picking) send({ type: 'setPart', id: picking.part.id, kind: work.kind, work: work.id })
    setPicking(null)
  }

  // Unity opens the editor of the new work; once saved, the part has it
  const create = (kind: PartWorkKind) => {
    if (picking === 'parallax') send({ type: 'openParallax', action: 'create' })
    else if (picking) send({ type: 'openPart', id: picking.part.id, action: 'create', kind })
    setPicking(null)
  }

  const renderPart = (part: MiniGamePart) => {
    const work = current.works[part.id] ?? null
    const open = (action: WorkAction) => work && send({ type: 'openPart', id: part.id, action, kind: work.kind })
    return (
      <PartSlot
        key={part.id}
        title={part.title}
        work={work}
        worksVersion={worksVersion}
        onPick={() => setPicking({ part })}
        onOpen={open}
        onClear={
          part.clearable && work ? () => send({ type: 'setPart', id: part.id, kind: work.kind, work: '' }) : undefined
        }
      />
    )
  }

  const saving = saveState === 'saving'
  // One of another artist is saved as an own version: also without changes
  const saveStatus = saving
    ? 'Guardando…'
    : saveState === 'failed'
      ? 'No pudimos guardar el juego. Probá de nuevo.'
      : changed
        ? 'Hay cambios sin guardar.'
        : saveState === 'saved'
          ? '¡Guardado!'
          : description.isCopy
            ? 'Este juego es de otro artista: al guardarlo se crea tu versión.'
            : ''

  return (
    <>
      <div className="minigame-editor-head">
        <h2 className="minigame-editor-title">{info.name.trim() || 'Mi juego'}</h2>
        <div className="minigame-editor-actions">
          <button type="button" className="button button-nav minigame-editor-restart" onClick={() => send({ type: 'restart' })}>
            Reiniciar
          </button>
          <button
            type="button"
            className="button button-primary minigame-editor-save"
            onClick={() => send({ type: 'save', ...info })}
            disabled={saving || (!changed && !description.isCopy)}
          >
            {description.isCopy ? 'Guardar mi versión' : 'Guardar'}
          </button>
        </div>
        <p className={`minigame-editor-notice ${saveState === 'failed' ? 'is-error' : ''}`} aria-live="polite">
          {refreshNotice ?? saveStatus}
        </p>
      </div>
      {/* What is changed while it is being saved may not be in it */}
      {saving && <div className="minigame-editor-blocker" />}

      <div className="minigame-tabs" role="group" aria-label="Qué querés cambiar">
        {tabs.map((t) => (
          <button
            key={t.id}
            type="button"
            className={`chip ${tab === t.id ? 'is-on' : ''}`}
            aria-pressed={tab === t.id}
            onClick={() => onTabChange(t.id)}
          >
            {t.label}
          </button>
        ))}
      </div>

      {tab === 'parts' && <div className="part-grid">{parts.map(renderPart)}</div>}

      {tab === 'backgrounds' && (
        <>
          <div className="part-grid">{backgrounds.map(renderPart)}</div>
          {current.parallax && (
            <>
              <h3 className="minigame-editor-subtitle">Objetos del fondo</h3>
              <div className="part-grid">
                {current.parallax.map((id, index) => (
                  <PartSlot
                    // The same object can be there several times
                    key={`${index}-${id}`}
                    title={`Objeto ${index + 1}`}
                    work={{ kind: 'object', id }}
                    worksVersion={worksVersion}
                    onOpen={(action) => send({ type: 'openParallax', action, index, work: id })}
                    onClear={() => send({ type: 'removeParallax', index, work: id })}
                  />
                ))}
                <PartSlot
                  title="Agregar"
                  work={null}
                  isAdd
                  worksVersion={worksVersion}
                  onPick={() => setPicking('parallax')}
                />
              </div>
            </>
          )}
        </>
      )}

      {tab === 'stories' && <div className="part-grid">{stories.map(renderPart)}</div>}

      {tab === 'settings' && (
        <MiniGameSettings
          settings={settings}
          values={current.values}
          onChange={(id, value) => send({ type: 'set', id, value })}
        />
      )}

      {tab === 'info' && (
        <MiniGameInfo
          info={info}
          onChange={onInfoChange}
          miniGameId={description.id}
          ownerId={description.ownerId}
          newThumb={newThumb}
          thumbState={thumbState}
          hasSplash={!!stories[0] && !!current.works[stories[0].id]}
          onTakeThumb={(from) => send({ type: from === 'preview' ? 'takeThumbnail' : 'useSplashThumbnail' })}
        />
      )}

      {picking && (
        <WorkPicker
          title={picking === 'parallax' ? 'Objeto del fondo' : picking.part.title}
          kind={picking === 'parallax' ? 'object' : picking.part.kind}
          selected={picking === 'parallax' ? null : (current.works[picking.part.id] ?? null)}
          onPick={pick}
          onCreate={create}
          onClose={closePicker}
        />
      )}
    </>
  )
}
