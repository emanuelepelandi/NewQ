# NewQ 0.6.0

- **Gruppi**: cue Gruppo che raccoglie le cue sotto di lui, con riquadro come in QLab, compressione ed espansione. Un GO fa partire la prima cue, le altre con i loro follow; il follow dell'ultima cue fa partire la cue dopo il gruppo. **All follow** imposta il follow di tutte le sue cue. Se una sua cue va in errore, anche il gruppo appare in errore.
- **Spostamento col mouse**: le cue si trascinano dall'icona a sinistra della riga, anche dentro e fuori dai gruppi (anche con Ctrl+↑/↓).
- **Scorciatoie come in QLab**: Ctrl+1 … Ctrl+9, Ctrl+0 creano dopo la cue selezionata Audio, Video, Immagine, Cattura, MIDI, Rete, Attesa, Fade, Stop, Nota; Ctrl+G un gruppo.
- **Secondo monitor**: all'apertura, se nessuna route video usa già un monitor, la route video esce sul monitor dove non c'è NewQ.
- **Loop**: le cue in loop si scorrono in *In esecuzione*; la colonna Durata mostra un giro (↻).
- **Cue Fade**: opacità attiva di default; il link non offre più *Fade out*.
- **Dispositivi**: Cattura e MIDI si scelgono solo dall'elenco dei dispositivi collegati.
- **Effetti**: slider con anteprima dell'immagine della cue.
- Un GO su una cue già in esecuzione non la fa più ripartire sovrapposta (opzione *Secondo GO: riavvia*).
- Corretto: la colonna Durata restava vuota per le cue appena create.
