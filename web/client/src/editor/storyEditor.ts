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
