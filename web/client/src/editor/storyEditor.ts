// The messages of the story editor with Unity (StoryWebEditor): Unity shows the story with its timeline and keeps
// its rules; this page shows the works to add, the name, saving and deleting

// It changes when the messages stop being compatible: this site and the Unity build are published apart
export const STORY_EDITOR_PROTOCOL = 1

// What the selected one is being replaced with
export type ReplacedKind = 'character' | 'object'

// Event storyState: the story as it is now. Sent when it opens and after each change
export interface StoryState {
  protocol: number
  // Empty: never saved
  id: string
  name: string
  // Of another artist: saving it makes a new story of the artist
  isCopy: boolean
  isPublic: boolean
  // An own story already saved
  canDelete: boolean
  // There is something not saved
  changed: boolean
  // The active keyframe has a background
  hasBackground: boolean
  // The characters in it: a story has each one only once
  usedCharacters: string[]
  // The kinds of balloons that can be added (WordBalloon.balloonTypes)
  balloons: string[]
  // The selected one is replaced by the next one picked of this kind. null: none
  replacing: ReplacedKind | null
  // The one whose tools are shown (clicked in the story). null: none
  selected: StorySelected | null
}

// The selected one: a character, an object or a balloon of the keyframe shown
export interface StorySelected {
  kind: 'character' | 'object' | 'balloon'
  // Its own name in the story: another one is another selection
  itemName: string
  // The character or object (a balloon: its kind)
  workId: string
  flipped: boolean
  // A character: the clip of its action and of its expression (null or empty: the default one)
  anim: string | null
  expression: string | null
  // A balloon
  text: string | null
  fontId: number
  // Names of the colors (empty: the ones of the balloon)
  bgColor: string | null
  fontColor: string | null
  // Just added: the cursor goes to its text
  focusText: boolean
}

export interface StoryOption {
  id: string
  label: string
}

export interface StoryFont {
  id: number
  label: string
  // In public/fonts/story
  file: string
}

export interface StoryColor {
  value: string
  label: string
  // "#rrggbb" (null: the one of the balloon, or transparent)
  color: string | null
}

// Event storyOptions: what the tools of the selected one offer. Sent once, before the first state
export interface StoryOptions {
  anims: StoryOption[]
  expressions: StoryOption[]
  fonts: StoryFont[]
  colors: StoryColor[]
}

// Event storyView: the editor of a work needs the whole page (full), or it is the story
export interface StoryView {
  full: boolean
}

// Event storySaved: the answer of save
export interface StorySaved {
  ok: boolean
}

export type StoryTab = 'backgrounds' | 'characters' | 'objects' | 'balloons' | 'info'

export type StoryWorkKind = 'character' | 'object' | 'background'

export type StoryCommand =
  // The background tools of Unity are shown only in its tab
  | { type: 'tab'; tab: StoryTab }
  // Added to the active keyframe, or in place of the one being replaced. balloon: id is its kind
  | { type: 'choose'; kind: StoryWorkKind | 'balloon'; id: string }
  // Unity opens the editor of a new work; once saved, it is added to the story
  | { type: 'create'; kind: StoryWorkKind }
  | { type: 'cancelReplace' }
  | { type: 'save'; name: string; isPublic: boolean }
  // Asked first. Then the editor closes
  | { type: 'delete' }
  // Tools of the selected one
  | { type: 'anim' | 'expression'; id: string }
  | { type: 'flip' | 'edit' | 'replace' | 'remove' | 'deselect' }
  | { type: 'scale'; up: boolean }
  | { type: 'rotate'; left: boolean }
  | { type: 'text'; text: string }
  | { type: 'font'; id: string }
  | { type: 'colors'; bg: string; font: string }
