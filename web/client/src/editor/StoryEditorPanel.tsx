import { useEffect, useId, useMemo, useRef, useState } from "react";
import type { SaveState } from "./MiniGameEditorPanel";
import type {
  StoryCommand,
  StoryOptions,
  StoryState,
  StoryTab,
  StoryWorkKind,
} from "./storyEditor";
import { StorySelectionTools } from "./StorySelectionTools";
import { WorkGrid } from "./WorkGrid";

// What the list of stories shows of it
export interface StoryInfo {
  name: string;
  isPublic: boolean;
}

interface Props {
  state: StoryState;
  // What the tools of the selected one offer. null: not told yet
  options: StoryOptions | null;
  send: (command: StoryCommand) => void;
  tab: StoryTab;
  onTabChange: (tab: StoryTab) => void;
  // Changes when a work may have been saved: the lists are read again
  worksVersion: number;
  // The name and privacy, saved or not
  info: StoryInfo;
  onInfoChange: (info: StoryInfo) => void;
  // There is something not saved
  changed: boolean;
  saveState: SaveState;
}

const tabs: { id: StoryTab; label: string }[] = [
  { id: "backgrounds", label: "Fondos" },
  { id: "characters", label: "Personajes" },
  { id: "objects", label: "Objetos" },
  { id: "balloons", label: "Diálogos" },
  { id: "info", label: "Info" },
];

const kindOfTab: Partial<Record<StoryTab, StoryWorkKind>> = {
  backgrounds: "background",
  characters: "character",
  objects: "object",
};

// Each kind of balloon (WordBalloon.balloonTypes). Unknown ones are shown by their id
const balloonLabels: Record<string, string> = {
  speech: "Diálogo",
  scream: "Grito",
  thought: "Pensamiento",
  generic: "Texto",
  title: "Título",
};

// The name given to a story saved without one
const DEFAULT_NAME = "Mi historia";

// The panel of the story editor: the backgrounds, characters, objects and balloons to add to the keyframe shown, and
// its name, privacy, saving and deleting
export function StoryEditorPanel({
  state,
  options,
  send,
  tab,
  onTabChange,
  worksVersion,
  info,
  onInfoChange,
  changed,
  saveState,
}: Props) {
  const used = useMemo(
    () => new Set(state.usedCharacters),
    [state.usedCharacters],
  );
  const [isDeleting, setIsDeleting] = useState(false);
  const saving = saveState === "saving";
  const kind = kindOfTab[tab];
  const replacing = state.replacing;

  // One of another artist is saved as an own version: also without changes
  const saveStatus = saving
    ? "Guardando…"
    : saveState === "failed"
      ? "No pudimos guardar la historia. Probá de nuevo."
      : changed
        ? "Hay cambios sin guardar."
        : saveState === "saved"
          ? "¡Guardado!"
          : state.isCopy
            ? "Esta historia es de otro artista: al guardarla se crea tu versión."
            : "";

  const save = () =>
    send({
      type: "save",
      name: info.name.trim() || DEFAULT_NAME,
      isPublic: info.isPublic,
    });

  return (
    <>
      <div className="minigame-editor-head">
        <h2 className="minigame-editor-title">
          {info.name.trim() || DEFAULT_NAME}
        </h2>
        <div className="minigame-editor-actions">
          <button
            type="button"
            className="button button-primary minigame-editor-save"
            onClick={save}
            disabled={saving || (!changed && !state.isCopy && !!state.id)}
          >
            {state.isCopy ? "Guardar mi versión" : "Guardar"}
          </button>
        </div>
        <p
          className={`minigame-editor-notice ${saveState === "failed" ? "is-error" : ""}`}
          aria-live="polite"
        >
          {saveStatus}
        </p>
      </div>
      {/* What is changed while it is being saved may not be in it */}
      {saving && <div className="minigame-editor-blocker" />}

      {/* Clicked in the story: its tools instead of the lists */}
      {state.selected && !replacing ? (
        <StorySelectionTools
          // Another one starts with its own tools
          key={state.selected.itemName}
          selected={state.selected}
          options={options}
          send={send}
        />
      ) : (
        <>
          <div
            className="minigame-tabs"
            role="group"
            aria-label="Qué querés agregar"
          >
            {tabs.map((t) => (
              <button
                key={t.id}
                type="button"
                className={`chip ${tab === t.id ? "is-on" : ""}`}
                aria-pressed={tab === t.id}
                onClick={() => onTabChange(t.id)}
              >
                {t.label}
              </button>
            ))}
          </div>

          {replacing && (
            <div className="story-replacing" role="status">
              <span>
                Elegí con qué reemplazar{" "}
                {replacing === "character" ? "el personaje" : "el objeto"}.
              </span>
              <button
                type="button"
                className="button button-nav"
                onClick={() => send({ type: "cancelReplace" })}
              >
                Cancelar
              </button>
            </div>
          )}

          {tab === "backgrounds" && !state.hasBackground && (
            <p className="minigame-editor-notice">
              Empecemos eligiendo un fondo.
            </p>
          )}

          {kind && (
            <WorkGrid
              // Each list keeps nothing of the other ones (search, kind)
              key={kind}
              kind={kind}
              onPick={(work) => send({ type: "choose", kind, id: work.id })}
              // While one is replaced, only the ones that exist
              onCreate={
                replacing ? undefined : () => send({ type: "create", kind })
              }
              used={kind === "character" ? used : undefined}
              version={worksVersion}
            />
          )}

          {tab === "balloons" && (
            <ul className="photo-grid story-balloons">
              {state.balloons.map((balloon) => (
                <li key={balloon}>
                  <button
                    type="button"
                    className="photo-option"
                    onClick={() =>
                      send({ type: "choose", kind: "balloon", id: balloon })
                    }
                  >
                    <span className="photo-thumb">
                      <BalloonIcon type={balloon} />
                    </span>
                    <span className="photo-name">
                      {balloonLabels[balloon] ?? balloon}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          )}

          {tab === "info" && (
            <StoryInfoForm
              info={info}
              onChange={onInfoChange}
              canDelete={state.canDelete}
              onDelete={() => setIsDeleting(true)}
            />
          )}
        </>
      )}

      {isDeleting && (
        <DeleteDialog
          onCancel={() => setIsDeleting(false)}
          onDelete={() => {
            setIsDeleting(false);
            send({ type: "delete" });
          }}
        />
      )}
    </>
  );
}

interface InfoProps {
  info: StoryInfo;
  onChange: (info: StoryInfo) => void;
  canDelete: boolean;
  onDelete: () => void;
}

// The tab "Info": its name, who can see it, and deleting it
function StoryInfoForm({ info, onChange, canDelete, onDelete }: InfoProps) {
  const nameId = useId();
  return (
    <div className="minigame-info">
      <div>
        <label className="work-dialog-label" htmlFor={nameId}>
          Nombre
        </label>
        <input
          id={nameId}
          className="field"
          value={info.name}
          maxLength={60}
          placeholder={DEFAULT_NAME}
          onChange={(e) => onChange({ ...info, name: e.target.value })}
        />

        <span className="work-dialog-label">Visibilidad</span>
        <div
          className="work-dialog-privacy"
          role="radiogroup"
          aria-label="Visibilidad"
        >
          {[false, true].map((isPublic) => (
            <button
              key={String(isPublic)}
              type="button"
              role="radio"
              aria-checked={info.isPublic === isPublic}
              className={`chip ${info.isPublic === isPublic ? "is-on" : ""}`}
              onClick={() => onChange({ ...info, isPublic })}
            >
              {isPublic ? "Pública" : "Privada"}
            </button>
          ))}
        </div>

        {canDelete && (
          <button
            type="button"
            className="button button-danger story-delete"
            onClick={onDelete}
          >
            Borrar historia
          </button>
        )}
      </div>
    </div>
  );
}

interface DeleteProps {
  onCancel: () => void;
  onDelete: () => void;
}

function DeleteDialog({ onCancel, onDelete }: DeleteProps) {
  const cancel = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    cancel.current?.focus();
    function onKey(e: KeyboardEvent) {
      if (e.key === "Escape") onCancel();
    }
    document.addEventListener("keydown", onKey);
    return () => document.removeEventListener("keydown", onKey);
  }, [onCancel]);

  return (
    <div
      className="work-dialog-backdrop leave-dialog"
      onMouseDown={(e) => e.target === e.currentTarget && onCancel()}
    >
      <div
        className="work-dialog"
        role="alertdialog"
        aria-modal="true"
        aria-labelledby="story-delete-title"
      >
        <h2 id="story-delete-title" className="work-dialog-heading">
          ¿Borrar esta historia?
        </h2>
        <p className="leave-dialog-text">No se puede deshacer.</p>
        <div className="work-dialog-actions">
          <button
            ref={cancel}
            type="button"
            className="button button-nav"
            onClick={onCancel}
          >
            Cancelar
          </button>
          <button
            type="button"
            className="button button-danger"
            onClick={onDelete}
          >
            Borrar
          </button>
        </div>
      </div>
    </div>
  );
}

// A drawing of each kind of balloon
function BalloonIcon({ type }: { type: string }) {
  const stroke = {
    fill: "#ffffff",
    stroke: "currentColor",
    strokeWidth: 2.4,
    strokeLinejoin: "round" as const,
  };
  let shape;
  switch (type) {
    case "scream":
      shape = (
        <path
          d="M8 14l5-5 3 4 5-6 2 5 6-3-2 6 6 2-5 4 4 5-6 0 1 6-6-3-3 5-3-5-5 3 0-6-6 0 4-5-5-3 6-2z"
          {...stroke}
        />
      );
      break;
    case "thought":
      shape = (
        <>
          <ellipse cx="24" cy="18" rx="15" ry="10" {...stroke} />
          <circle cx="13" cy="33" r="3.2" {...stroke} />
          <circle cx="8" cy="40" r="2" {...stroke} />
        </>
      );
      break;
    case "generic":
      shape = <rect x="7" y="11" width="34" height="22" rx="3" {...stroke} />;
      break;
    case "title":
      shape = (
        <>
          <rect x="5" y="15" width="38" height="16" rx="2" {...stroke} />
          <path
            d="M12 23h24"
            stroke="currentColor"
            strokeWidth="3"
            strokeLinecap="round"
          />
        </>
      );
      break;
    default:
      shape = (
        <path
          d="M10 8h28a5 5 0 015 5v14a5 5 0 01-5 5H22l-9 8 2-8h-5a5 5 0 01-5-5V13a5 5 0 015-5z"
          {...stroke}
        />
      );
  }
  return (
    <svg
      viewBox="0 0 48 48"
      width="64"
      height="64"
      aria-hidden="true"
      className="story-balloon-icon"
    >
      {shape}
    </svg>
  );
}
