# NewQ - Changelog

Storico delle modifiche a NewQ. La prima parte descrive le funzioni presenti all'inizio del changelog (commit `74ce982`, 2026-10-11); da lì in poi ogni modifica viene aggiunta in coda, nella sezione *Modifiche*, dalla più vecchia alla più recente.

Formato di ogni voce:

```
### AAAA-MM-GG - Titolo breve (commit `abcdef0`)
- **Aggiunto** / **Cambiato** / **Corretto** / **Rimosso**: cosa, dal punto di vista di chi usa NewQ.
```

---

## Stato di partenza (2026-10-11)

NewQ è uno show control per Windows ispirato a QLab: una lista di cue lanciate con **GO** che pilotano audio, video, immagini, sorgenti dal vivo, MIDI e dispositivi in rete. Interfaccia in italiano, tema scuro (ModernWpfUI), uscite video su GPU (Direct3D 11).

### Tipi di cue

| Cue | Funzioni |
|---|---|
| **Audio** | WAV, MP3, AIFF, FLAC, M4A/AAC, WMA. Volume in dB, inizio/fine (trim), loop, fade in, fade out finale. Suona su una route audio; uscita WASAPI (condivisa o esclusiva) o ASIO. Mixer sempre attivo per un GO immediato. |
| **Video** | Motore libVLC (H.264, HEVC, VP9, AV1, ProRes, HAP, DNxHD; MP4/MOV/MKV/AVI/WMV…), decodifica hardware. Precaricamento: primo fotogramma ~70 ms dopo il GO, riproduzione fluida a 60 fps. Composizione GPU verso le route video, fade da/verso il nero, opacità, layer, adattamento (letterbox, riempi, stira, originale), volume, loop senza stacchi. L'audio esce sulla scheda della sua route audio, con volume indipendente per ogni video. |
| **Immagine** | PNG/JPG/BMP/GIF/TIFF sulle route video (sopra ai video), layer, opacità, fade, durata (0 = finché fermata). Decodifica anticipata. |
| **Cattura** | Sorgente dal vivo (webcam, HDMI/SDI con scheda di acquisizione) via DirectShow: dispositivo, ingresso audio, risoluzione e frequenza, layer, opacità, fade, volume. Si apre in anticipo quando è la prossima; più cue sulla stessa sorgente la condividono; in pausa l'immagine si congela. |
| **MIDI** | Note On/Off, Control Change, Program Change, Pitch Bend, MIDI Show Control, SysEx. |
| **Rete** | OSC su UDP, OSC su TCP (SLIP), testo/byte su UDP o TCP con escape (`\r \n \t \0 \\ \xHH`). |
| **Attesa** | Pausa temporizzata nella sequenza. |
| **Fade** | Porta volume e/o opacità di una cue in esecuzione a un nuovo valore e, se richiesto, la ferma. |
| **Stop** | Ferma una cue o tutte, con fade opzionale. |

### Sequenza

- **GO** lancia la cue al playhead; **pre-wait** ritarda l'avvio di ogni cue.
- **Follow**: *Nessuno*, *Auto follow* (la successiva parte alla fine), *Wait follow* (parte post-wait secondi dopo la fine). Una cue fermata a mano non fa partire la successiva.
- **Link**: quando una cue parte agisce su un'altra cue per numero: *Avvia* (insieme, con il suo pre-wait), *Ferma*, *Fade out*. Dopo un GO il playhead salta le cue subito sotto già avviate.
- **Giri vietati**: un giro di link *Avvia* (1 avvia 2, 2 avvia 1) viene rifiutato in modifica con il messaggio "Link non consentito: loop 1 -> 2 -> 1 infinito"; i giri attraverso un follow sono consentiti; un giro senza nulla che duri viene fermato dall'engine.
- **Armata / disarmata**: una cue disarmata viene saltata ma mantiene il follow.
- **--SHOW START-- / --SHOW END--**: righe fisse in testa e in coda, non eliminabili né spostabili. Il playhead parte da START; *GO dedicato* decide se START ha un GO proprio. Dopo l'ultima cue il playhead si ferma su END.
- I workspace delle versioni precedenti si convertono all'apertura (route, auto-continue → link).

### Trasporto e comandi

- **GO**, **Pausa / Riprendi** (tutto, o ogni cue singolarmente dal pannello *In esecuzione*, con scrubbing della barra in pausa).
- **Fade cue**: fade out della cue selezionata e poi stop (anche per ogni cue in esecuzione).
- **Stop**: fade out di tutto; premuto due volte entro 1,5 s ferma subito.
- **E-STOP**: ferma subito tutto.
- Avvio della cue selezionata senza spostare il playhead; frecce per spostare il playhead da qualunque punto della finestra.
- Blocco del doppio GO (ms impostabili).

### Lista delle cue e pannelli

- Lista con playhead, tipo, nome, destinazione e colonne opzionali (Visualizza → Colonne): route video/audio, volume e opacità (per le cue Fade il valore dato al target), layer, pre/post-wait, durata, fade in/out, loop, follow, link, armata, note, stato.
- Creazione dalla barra o trascinando file; duplica, sposta, elimina (con conferma).
- **Proprietà cue** a destra: si nasconde (Ctrl+I) e si riapre dal menu o con clic destro su una cue; in Safe si nasconde da solo.
- Pannello **In esecuzione / Log** nascondibile.
- Meter di uscita stereo con picco e clip, mini-meter e indicatore CLIP per ogni cue audio.

### Timeline (Visualizza → Timeline, Ctrl+T)

- Lo show previsto GO per GO: blocchi separati da varchi **GO n** (prossimo verde pieno, futuri verde tenue, passati grigi; varco **START** se START ha un GO dedicato).
- Barre per cue con la forma del livello (fade in/out, cue Fade, Stop); cue di controllo come barre rosa uniformi; cue senza fine tratteggiate; primo fotogramma di video e immagini.
- Corsie per route o per tipo, righe separate per le cue sovrapposte.
- Un cursore verde per ogni GO in corso, sul tempo reale di riproduzione (pause e scrubbing inclusi); cursore arancio nel varco del prossimo GO a show finito. Cue in fade verso lo stop in arancione.
- Zoom, Adatta, *Segui il playhead* (durante lo show la vista avanza con il cursore), **Ricalcola** (rilegge durate e anteprime).

### Uscite, route e test (Strumenti → Impostazioni)

- **Generale**: driver audio (WASAPI/ASIO), dispositivo, latenza, modalità esclusiva, volume master, uscita MIDI predefinita, OSC in ingresso, controllo web.
- **Controllo** (salvati nel workspace): tempo di fade dello Stop, tempo del Fade cue, blocco doppio GO.
- **Route audio**: scheda, coppia di canali, gain da −60 a +12 dB, muto, meter.
- **Route video**: canvas e uscite su monitor o finestra di anteprima; porzione del canvas, posizione e scala, keystone/corner pin, warping fino a 8×8, edge blending con gamma e curva, *Affianca uscite in blend*, griglia di test, identificazione delle uscite.
- **Test video**: fluidità, griglia, barre colore, rampa di grigi, scacchiera, campiture piene.
- **Test audio**: sinusoide, rumore rosa e bianco, sweep logaritmico, canali singoli o alternati.
- **Scorciatoie**: ogni comando riassegnabile o senza tasto.

### Controllo remoto

- **OSC** (UDP, porta 53000), indirizzi compatibili QLab: `/go`, `/stop` (E-STOP), `/panic` (Stop), `/pause`, `/resume`, `/playhead/next`, `/playhead/previous`, `/cue/{n}/start`, `/cue/{n}/stop`, `/cue/{n}/select`.
- **Controllo web** (spento all'inizio): pagina per telefoni e tablet sulla rete locale con prossima cue, timeline dal vivo e tasti GO, Pausa/Riprendi, Fade cue, Stop, E-STOP, frecce del playhead.

### Sicurezza in scena

- **Modalità Safe**: blocca modifiche, impostazioni e operazioni rischiose; GO e trasporto restano attivi; uscire dall'app chiede conferma.
- **Show Check** (Ctrl+K): rundown a buio e in muto che controlla file, formati, livelli (clip previsto), uscite e dispositivi, numeri duplicati, target di Fade/Stop/Link, follow su cue senza fine, loop di link.
- Salvataggio atomico, errori nel log senza finestre bloccanti, timer di sicurezza sugli stop, timer di sistema a 1 ms.

### Strumenti di sviluppo

- `tools/stress/Run-StressTest.ps1`: stress test standard e ripetibile; le misure vanno in `PERFORMANCE.md`.
- Diagnostica con la variabile `NEWQ_DEBUG` (log in `%TEMP%\newq-debug.log`).

---

## Modifiche

### 2026-10-11 - Password e indirizzo del controllo web (commit `e7608bf`)
- **Aggiunto**: password della pagina web in *Impostazioni → Generale → Controllo web*; vuota = pagina libera. Con la password la pagina chiede l'accesso e il browser resta autenticato finché la password non cambia o NewQ non si riavvia; dopo 5 password sbagliate in un minuto il dispositivo aspetta 30 secondi.
- **Aggiunto**: l'indirizzo da aprire sul telefono o tablet compare nelle impostazioni (si aggiorna con la porta) e nella barra di stato, con tutti gli indirizzi nel tooltip; un clic lo copia.
- **Corretto**: i client che inviano `Expect: 100-continue` non aspettano più ~350 ms a ogni comando.

### 2026-10-11 - Tolto il dispositivo audio dalle impostazioni generali (commit `e994b89`)
- **Rimosso**: *Impostazioni → Generale → Dispositivo di uscita*. Sceglieva solo la scheda delle route audio lasciate su "Predefinita", un doppione della scheda che ogni route ha già.
- **Cambiato**: nelle route audio la scheda "Predefinita" è ora la scheda predefinita di Windows.

### 2026-10-12 - Installer e aggiornamenti automatici (commit `833c0b4`)
- **Aggiunto**: installer `NewQ-win-Setup.exe` (installazione per l'utente, senza permessi di amministratore, collegamenti nel menu Start e sul desktop), creato con `tools/release/Build-Release.ps1`; guida in `tools/release/README.md`.
- **Aggiunto**: aggiornamenti automatici dalle release GitHub. All'avvio NewQ installato controlla se c'è una versione nuova, mostra versione e note e chiede se installarla; durante la riproduzione non chiede nulla e lo annota nel log. Gli aggiornamenti scaricano solo le differenze quando possibile.
- **Aggiunto**: *Strumenti → Cerca aggiornamenti…* e la versione installata nel menu.

### 2026-10-12 - Avanzamento nei blocchi della timeline e colori delle cue (commit `9fc54b8`)
- **Cambiato**: niente più cursori sulla timeline: la parte già riprodotta di ogni cue in corso diventa verde, sul tempo reale di riproduzione. Vale anche per la pagina web. *Segui il playhead* funziona come prima.
- **Cambiato**: le cue Cattura non sono più verdi (ora giallo oliva): il verde indica l'avanzamento.
- **Aggiunto**: *Impostazioni → Grafica*: colore di ogni tipo di cue (codice esadecimale o tavolozza, ripristino singolo o di tutti), applicato a badge, timeline e pagina web.

### 2026-10-13 - Cursori o riempimento, lampeggio delle cue Cattura (commit `5bd09ed`)
- **Aggiunto**: *Impostazioni → Grafica → Avanzamento*: "Riempimento dei blocchi" (predefinito) o "Cursori" (un cursore per GO, come prima). Vale anche per la pagina web.
- **Corretto**: le cue Cattura non mostravano un avanzamento sensato (una sorgente live non ha una posizione): ora, finché sono attive, il loro blocco lampeggia piano di verde, nell'app e nella pagina web.

### 2026-10-18 - Loop nella timeline (commit `dc504f8`)
- **Corretto**: le cue in loop non avanzavano all'inizio, poi seguivano il GO successivo e si fermavano con lui. Ora, come le Cattura e le immagini fisse, finché sono attive il loro blocco lampeggia piano di verde, nell'app e nella pagina web. Anche *Segui il playhead* non si basa più sul tempo di un loop.

### 2026-10-18 - Nuova disposizione della finestra principale (commit `1fce1b8`)
- **Cambiato**: la timeline è spenta all'inizio (Visualizza → Timeline per riaccenderla).
- **Cambiato**: il pannello *In esecuzione* è a destra della lista, al posto delle proprietà, in stile QLab: una riga per cue con sfondo verde che segue l'avanzamento, durata e tempo mancante in sovraimpressione, pulsanti pausa, fade e stop. Colori per pre-wait, pausa e fade; le cue senza fine hanno la riga tutta verde tenue. In pausa si scorre con un clic o trascinando sulla riga.
- **Cambiato**: le *Proprietà cue* sono in basso, a tutta larghezza, divise in pagine (Base, Trigger e le pagine del tipo di cue). Tra cue dello stesso tipo resta aperta la stessa pagina.
- **Cambiato**: il Log non è più una scheda sotto la lista: si apre in una finestra a parte da *Strumenti → Log…*, solo fuori dalla modalità Safe (attivando Safe si chiude).

### 2026-10-18 - Pagina web: In esecuzione al posto della timeline (commit `a9a350e`)
- **Cambiato**: la pagina di controllo web non mostra più la timeline: al suo posto c'è *In esecuzione* come nell'app, con riga verde che segue l'avanzamento, durata e tempo mancante, colori per pre-wait, pausa e fade, e pulsanti pausa, fade e stop per ogni cue.
- **Cambiato**: per le cue senza fine la riga mostra solo "∞" (anche nell'app).
- **Rimosso**: `/api/timeline`; con il controllo web acceso NewQ non calcola più la timeline se il pannello è nascosto.

### 2026-10-18 - Font di In esecuzione (commit `0123139`)
- **Cambiato**: in *In esecuzione* (app e pagina web) durata e tempo mancante usano il font dell'interfaccia invece di quello monospaziato, con cifre a larghezza fissa per non far ballare i numeri.

### 2026-10-18 - Hold on finish, finestra di anteprima, bande nere dei video (commit `f2f732f`)
- **Aggiunto**: per le cue Video, **Hold on finish** (pagina *Tempo e loop*), come *Hold at end* di QLab: a fine file resta l'ultimo fotogramma e la cue resta attiva finché non viene fermata o sfumata; il follow parte alla fine del file. Senza effetto con Loop; il fade out finale non si applica.
- **Cambiato**: la finestra di anteprima video non si ridimensiona più trascinando i bordi né si ingrandisce: larghezza e altezza in pixel si impostano in *Impostazioni → Generale → Finestra di anteprima video* (960×540 di default).
- **Corretto**: i video non riempivano del tutto le uscite (due sottili bande nere ai lati): libVLC forniva i fotogrammi alla dimensione codificata (es. 1920×1088 invece di 1920×1080). Ora si usano le dimensioni reali della traccia, anche per i file che le comunicano solo dopo l'avvio (MPEG-TS).

### 2026-10-19 - Inizio e fine dei video, editor con forma d'onda (commit `c9fa070`)
- **Aggiunto**: le cue Video si riproducono da un punto di inizio a un punto di fine del file, come già l'audio (anche in loop e con Hold on finish). La durata dei video compare nella lista.
- **Aggiunto**: nella pagina *Tempo e loop* di audio e video, un editor con la forma d'onda del file: si trascinano inizio, fine, fade in e fade out (Ctrl = preciso, frecce per i ritocchi, Ctrl+rotella = zoom); una linea verde mostra la posizione mentre la cue suona.
- **Corretto**: dopo un GO che cambiava il tipo di cue mostrato nelle Proprietà, il cursore poteva finire nel campo Note (uno Spazio scriveva invece di dare GO). Ora la tastiera torna alla lista, e un clic sulle linguette delle Proprietà non le toglie più il focus.

### 2026-10-19 - Pagine delle Proprietà cliccabili (commit `b731c17`)
- **Corretto**: dopo la modifica precedente le pagine delle Proprietà non si potevano più aprire con un clic. Ora un clic apre la pagina e la tastiera resta sulla lista (Spazio = GO).

### 2026-11-11 - Scelta della scheda grafica, decodifica video su GPU
- **Aggiunto**: *Impostazioni → Generale → Video → Scheda grafica*: "Predefinita di Windows" o una scheda precisa. Composizione e uscite passano subito alla scheda scelta; se manca si usa la predefinita (avviso nel log).
- **Aggiunto**: *Decodifica hardware* (attiva di default), per tornare alla decodifica su CPU in caso di problemi del driver.
- **Corretto**: i video erano decodificati sempre dalla CPU: libVLC spegne la decodifica hardware quando i fotogrammi arrivano in memoria, come in NewQ. Ora i file chiedono di nuovo la GPU (D3D11VA, poi DXVA2, altrimenti CPU). Stress test: CPU media 13 → 11 %, massimo 23 → 12 %.
- **Corretto**: il compositore usava sempre la scheda predefinita di Windows, ignorando quella scelta. La decodifica di libVLC usa per forza la scheda predefinita del processo: sui PC con scheda integrata e dedicata NewQ imposta la preferenza GPU di Windows per NewQ.exe (attiva dal prossimo avvio); dove Windows non lo consente lo dice il log.

### 2026-11-11 - Test pattern più professionali
- **Cambiato**: *Fluidità* ridisegnato: Hz reali dello schermo e frame persi misurati (statistiche DXGI, da quando il pattern appare), timecode dell'orologio comune uguale su tutte le uscite (sync tra proiettori), tre corsie a passo fisso per frame (4/8/16 px), striscia con una cella per refresh e scia, legenda essenziale.
- **Cambiato**: *Griglia* simmetrica dal centro (prima le linee centrali erano sdoppiate), con cerchi negli angoli, frecce sui bordi, area di sicurezza al 5 %, zone a righe di 1 pixel e risoluzione del canvas.
- **Cambiato**: *Barre colore* in disposizione SMPTE con PLUGE; *Rampa di grigi* con gradini numerati e zone 0–10 % e 90–100 %; *Scacchiera* con caselle quadrate dal centro.
- **Cambiato**: testi dei pattern e numero di *Identifica uscite* con un font a punti nitido a ogni risoluzione. Costo GPU di ogni pattern pari a un colore pieno (~2 % su GTX 1070, 1080p a 75 Hz).

### 2026-11-11 - Fluidità semplificata, testi in Segoe UI
- **Cambiato**: *Fluidità* ridotto all'essenziale: cinque barre alla stessa velocità, ciascuna aggiornata al proprio framerate (60, 50, 30, 25, 24 fps, indicati a fianco), e il contatore dei frame. Tolti timecode, Hz misurati, frame persi, striscia e legenda.
- **Cambiato**: i testi dei pattern (contatore, framerate, risoluzione della griglia, valori della rampa) usano Segoe UI, il font dell'interfaccia, al posto del font a punti.
- **Corretto**: *Identifica uscite* torna alle cifre di prima.

### 2026-11-11 - Script di rilascio
- **Corretto**: `Build-Release.ps1` falliva se in `artifacts\releases` restavano i pacchetti di una build locale della stessa versione (vpk rifiuta una versione già presente). Ora la cartella si svuota prima di scaricare la release precedente.

### 2026-11-12 - .NET 10
- **Cambiato**: NewQ passa da .NET 7 (fuori supporto da maggio 2024) a .NET 10 LTS (supportato fino a novembre 2028). Serve l'SDK .NET 10; sul PC dello show non cambia nulla (build self-contained).
- **Cambiato**: avviso WFO0003 disattivato come WFAC010 (DPI già dichiarato in `app.manifest`); README, guida di rilascio e stress test aggiornati.

### 2026-11-12 - Stop e PANIC
- **Cambiato**: **Stop** (S) ferma subito la cue selezionata.
- **Cambiato**: **E-STOP** torna **PANIC** (Esc): fade out di tutte le cue in esecuzione nel tempo impostato (*Impostazioni → Controllo → PANIC*). Menu, controllo web e risposte OSC aggiornati; indirizzi OSC invariati.

### 2026-11-15 - Route facoltative, effetti, scala e posizione
- **Cambiato**: le route audio e video si possono eliminare tutte se nessuna cue le usa. Creando una cue senza la route del suo tipo, NewQ lo segnala e apre la pagina delle route; la cue resta e riceve la prima route creata. Show Check segnala le cue senza route.
- **Cambiato**: un nuovo workspace ha una route video senza uscite (prima: finestra di anteprima). Show Check segnala come errore una route senza uscite solo se una cue la usa.
- **Nuovo**: video e immagini, pagina *Scala e posizione* (scala X/Y in %, posizione X/Y in pixel del canvas) e pagina *Effetti* (Hue, saturazione, contrasto, luminosità, inverti colore), sulla GPU e modificabili dal vivo.
- **Corretto**: README, i test spenti dal PANIC (non più dallo Stop).
- **Nuovo**: cue **Nota**, vuota: riga separatrice in evidenza nella lista; follow e link funzionano.
- **Cambiato**: senza route audio e senza cue che ne hanno bisogno, la spia audio della barra di stato è neutra e indica "nessuna route audio".

### 2026-11-15 - Scrubbing e CLIP
- **Nuovo**: nel pannello *In esecuzione* la barra di una cue si scorre anche mentre suona, non solo in pausa, indipendentemente da Safe. Un lucchetto nell'intestazione del pannello blocca lo scorrimento (salvato nelle impostazioni).
- **Cambiato**: gli indicatori **CLIP** (uscita e cue) spariscono da soli in dissolvenza 1,5 s dopo l'ultimo clip; il clic sul pulsante 0 dB li azzera ancora subito.

### 2026-11-25 - Gruppi, spostamento col mouse, slider degli effetti
- **Nuovo**: cue **Gruppo** (pulsante *Gruppo*, menu Cue). Le cue entrano trascinandole con la manina o con Ctrl+↑/↓. 
- **Nuovo**: le cue si spostano trascinandole dalla manina che compare a sinistra della riga; una barra verde mostra dove verranno inserite.
- **Cambiato**: niente più triangolino del playhead nella lista (la riga selezionata è la prossima cue). Il nome di una cue si modifica solo nelle Proprietà.
- **Cambiato**: pagina *Effetti* con slider (la traccia mostra l'effetto, doppio clic = neutro) e anteprima dell'immagine della cue con gli effetti applicati.
- **Corretto**: un GO su una cue già in esecuzione (per esempio in loop) la faceva ripartire sovrapposta a sé stessa, senza una nuova riga in *In esecuzione*. Ora non fa nulla, come in QLab; l'opzione *Secondo GO: riavvia* (pagina Trigger) la ferma e la fa ripartire.
- **Corretto**: lo stress test non creava più il workspace di prova (route facoltative).

### 2026-11-26 - Grafica dei gruppi
- **Cambiato**: i gruppi aperti hanno un riquadro attorno ai nomi delle loro cue (come QLab) al posto della linea verticale; icona del gruppo a quattro quadrati.
- **Nuovo**: i gruppi si comprimono e si espandono con la freccina a sinistra del nome; lo stato si salva col workspace. Il playhead salta le cue nascoste; se un GO o uno spostamento porta il playhead dentro un gruppo compresso, il gruppo si riapre.
- **Cambiato**: l'icona di trascinamento delle cue è ora a tre righe con i puntini.
- **Corretto**: le etichette della pagina *Effetti* sono bianche come le altre intestazioni dei campi.

### 2026-11-26 - All follow dei gruppi
- **Nuovo**: proprietà **All follow** del gruppo (*Nessuno*, *Auto follow*, *Wait follow*): cambiandola, tutte le cue del gruppo prendono quel follow; ognuna resta modificabile a mano.
- **Cambiato**: i workspace con le vecchie modalità si convertono all'apertura: *In sequenza* diventa All follow = Auto follow; *Tutte insieme* ed *Entra* tengono i follow delle loro cue.

### 2026-12-05 - Correzioni: gruppi, fade, scorciatoie, durata, loop, dispositivi (commit `e10c915`…`8393f82`)
- **Corretto**: se una cue di un gruppo va in errore, anche il gruppo appare in errore (rosso, anche mentre è in corso) finché la cue non riparte.
- **Nuovo**: all'apertura di NewQ con un secondo monitor, se nessuna route video usa già un monitor, la route video esce sul monitor dove non c'è NewQ (il secondo, o il primo se NewQ è sul secondo).
- **Cambiato**: nelle nuove cue Fade anche *Fade opacità* è attivo di default.
- **Rimosso**: l'opzione *Fade out* dal link delle cue Fade.
- **Cambiato**: il follow dell'ultima cue di un gruppo fa partire la cue dopo il gruppo (prima si fermava nel gruppo); il follow del gruppo non la fa ripartire.
- **Nuovo**: Ctrl+1 … Ctrl+9, Ctrl+0 creano dopo la cue selezionata la cue in quella posizione della barra (Audio, Video, Immagine, Cattura, MIDI, Rete, Attesa, Fade, Stop, Nota); Ctrl+G un gruppo. Riassegnabili in *Scorciatoie da tastiera*; menu e tooltip le mostrano.
- **Corretto**: la colonna *Durata* restava vuota per le cue appena create (la durata del file si leggeva solo riaprendo il workspace); per i video non letti da libVLC usa la durata letta dalle anteprime. Le cue in loop mostrano la durata di un giro con ↻.
- **Nuovo**: le cue audio e video in loop si scorrono in *In esecuzione*; la barra mostra il giro in corso.
- **Cambiato**: nelle cue Cattura (sorgente, audio), MIDI (dispositivo) e nelle Impostazioni (uscita MIDI predefinita) il dispositivo si sceglie solo dall'elenco, non si scrive; un dispositivo salvato ma scollegato resta nell'elenco.

### 2026-12-05 - Versione 0.6.0
- **Cambiato**: versione 0.6.0, note di rilascio in `notes.md`.
