// The messages of the minigame editor with Unity (MiniGameWebEditor): Unity has the rules of each mechanic
// and plays the preview; this page shows the parts and settings it describes and tells it every change

// It changes when the messages stop being compatible: this site and the Unity build are published apart
export const MINIGAME_EDITOR_PROTOCOL = 2

export interface SettingOption {
  value: string
  label: string
  // Of its swatch, "#rrggbb" (colors only; null: the default one or a transparent one)
  color: string | null
}

export interface MiniGameSetting {
  id: string
  title: string
  kind: 'number' | 'choice' | 'color'
  value: string
  // Its value in the original of Fabulab (null: not known yet, or there is no original)
  official: string | null
  // Numbers have none
  options: SettingOption[] | null
  // Numbers between two values: a slider is shown too (null or missing: any number, or an older Unity build)
  range?: SettingRange | null
}

export interface SettingRange {
  min: number
  max: number
  // What the slider moves each time
  step: number
}

export type PartWorkKind = 'character' | 'object' | 'background' | 'story'

// What can be done with the work of a part: in its own editor (Unity), or refresh: the copy the minigame keeps of it
// is replaced by the work as it is now (not a story), answered with minigameWorkRefreshed
export type WorkAction = 'create' | 'edit' | 'duplicate' | 'refresh'

// Event minigameWorkRefreshed: the work had changed (the minigame shows the new one, not saved yet), or its copy was
// already the same
export interface MiniGameWorkRefreshed {
  changed: boolean
}

// The work a part shows
export interface PartWork {
  kind: PartWorkKind
  id: string
}

// A character, object, background or story of the game
export interface MiniGamePart {
  id: string
  title: string
  // What can be picked for it. figure: a character or an object
  kind: PartWorkKind | 'figure'
  // It can be left empty
  clearable: boolean
  // null: empty
  work: PartWork | null
}

// Event minigameDescription
export interface MiniGameDescription {
  protocol: number
  id: string
  name: string
  // Of another artist: saving it makes a copy
  isCopy: boolean
  settings: MiniGameSetting[]
  parts: MiniGamePart[]
  backgrounds: MiniGamePart[]
  // The ids of the objects of the background. null: this game has none
  parallax: string[] | null
  stories: MiniGamePart[]
  isPublic: boolean
  // The artist of its thumbnail
  ownerId: string
  // There is something not saved
  changed: boolean
}

// Event minigameThumb: the thumbnail just taken (data URL). null: it could not be taken
export interface MiniGameThumb {
  image: string | null
}

// Event minigameSaved: the answer of save
export interface MiniGameSaved {
  ok: boolean
}

// Event minigameView: the editor of a work needs the whole page (full), or it is only the preview
export interface MiniGameView {
  full: boolean
}

// Event minigameValues: everything as Unity kept it after a change
export interface MiniGameValues {
  // The value of each setting, by its id
  values: Record<string, string>
  // The work of each part, by its id
  works: Record<string, PartWork | null>
  parallax: string[] | null
  changed: boolean
}

export type MiniGameCommand =
  | { type: 'set'; id: string; value: string }
  // work: its id (empty: the part is left empty)
  | { type: 'setPart'; id: string; kind: PartWorkKind; work: string }
  | { type: 'addParallax'; work: string }
  | { type: 'removeParallax'; index: number; work: string }
  // kind: of the new work (create)
  | { type: 'openPart'; id: string; action: WorkAction; kind: PartWorkKind }
  // create: a new object at the end of the list (without index and work)
  | { type: 'openParallax'; action: WorkAction; index?: number; work?: string }
  // From what the preview shows now, or the picture of the splash story
  | { type: 'takeThumbnail' }
  | { type: 'useSplashThumbnail' }
  | { type: 'save'; name: string; isPublic: boolean }
  | { type: 'restart' }

// Where the metadata and the pictures of each kind of work are (metadata/{folder}, images/{uid}/{folder})
export function folderOf(kind: PartWorkKind): 'characters' | 'so' | 'stories' {
  return kind === 'character' ? 'characters' : kind === 'story' ? 'stories' : 'so'
}
