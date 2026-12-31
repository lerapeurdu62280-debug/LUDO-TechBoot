function bootModuleStatus(){const list=[['Wimboot',usbState.wimbootState??(usbState.wimboot?'verified':'missing'),'WIM'],['VHDboot',usbState.vhdbootState??'unknown','VHD/VHDX Windows']];return list.map(([name,state,format])=>{if(state==='verified')return '<p>Module '+name+' vérifié · '+format+'</p>';if(state==='unknown')return '';const issue={missing:'absent',different:'différent de la version officielle attendue',unreadable:'illisible'}[state]||'non vérifié';return '<p class="amber">Module '+name+' '+issue+' : '+format+' non validé. Utilisez Mettre à jour la clé.</p>';}).join('');}
let usbTimer;
async function usbWizard(updateDisk=null){
  try{
    const r=await api('usbPhysical');
    modal('Créer une clé LUDO TechBoot','<div class="stack"><div class="kicker">1 · Choisir la clé physique</div><p>Disques USB uniquement. Les disques internes et partitions EFI sont exclus.</p><label class="field">Périphérique USB<select id="usbDevice"><option value="">Sélectionner un disque</option>'+r.devices.map((d,i)=>'<option value="'+i+'">'+esc('Disque '+d.disk+' · '+d.model+' · '+(d.size/1e9).toFixed(1)+' Go · '+(d.letters||'sans lettre'))+'</option>').join('')+'</select></label><div class="actions"><button id="usbRefresh">Actualiser</button></div><div class="kicker">2 · Mode de préparation</div><label class="field">Action<select id="usbMode"><option value="create">Créer et formater la clé (efface toutes les données)</option><option value="update">Mettre à jour la clé complète sans formater</option></select></label><p class="warn" id="usbWarning">Le formatage crée la partition Ventoy EFI et la partition de données. Tous les fichiers du disque choisi seront effacés.</p><div class="kicker">3 · Contenu à installer</div><p>Ventoy, thème LUDO TechBoot, 13 catégories ISO, Windows Live 10 et 11, WinRE 10 et 11, logiciels portables, documents, rapports et sauvegardes.</p><p>Les modules Wimboot et VHDboot, les Live et les deux WinRE sont installés automatiquement. Vos autres ISO peuvent être ajoutés directement sur la clé.</p><label class="field"><span id="usbConfirmationLabel">Choisissez une clé pour afficher la confirmation</span><input id="usbConfirm" autocomplete="off"></label><button class="primary" id="usbStart" '+(!r.kit?'disabled':'')+'>Créer ma clé USB</button><p id="usbNote" class="muted" role="status">'+(!r.kit?'Pack d’outils manquant.':!r.devices.length?'Aucun disque USB éligible détecté.':'')+'</p></div>');
    function refresh(){
      const v=$('#usbDevice').value, format=$('#usbMode').value==='create', d=v===''?null:r.devices[Number(v)];
      $('#usbConfirmationLabel').textContent=d?'Saisir '+(format?'EFFACER DISQUE ':'PREPARER DISQUE ')+d.disk:'Choisissez une clé';
      $('#usbWarning').textContent=format?'ATTENTION : toutes les données du disque sélectionné seront effacées.':'Aucun formatage. Les fichiers existants différents seront conservés et signalés.';
      $('#usbStart').textContent=format?'Créer la clé complète':'Mettre à jour la clé complète';
      $('#usbNote').textContent=d?(d.ventoy?'Ventoy détecté sur ce disque.':'Ventoy non confirmé sur ce disque.'):'Sélectionnez un disque USB.';
      $('#usbConfirm').value='';
    }
    $('#usbRefresh').onclick=()=>usbWizard(updateDisk);
    $('#usbDevice').onchange=()=>{const v=$('#usbDevice').value;if(v!=='')$('#usbMode').value=r.devices[Number(v)].ventoy?'update':'create';refresh()};$('#usbMode').onchange=refresh;
    if(updateDisk!==null){
      const index=r.devices.findIndex(d=>d.disk===updateDisk&&d.ventoy);
      if(index<0){$('#usbNote').textContent='Clé Ventoy non confirmée. Actualisez sans formater.';$('#usbStart').disabled=true;return;}
      $('#usbDevice').value=String(index);$('#usbDevice').disabled=true;$('#usbMode').value='update';$('#usbMode').disabled=true;refresh();
    }
    $('#usbStart').onclick=async()=>{
      const v=$('#usbDevice').value;if(v==='')return $('#usbNote').textContent='Sélectionnez une clé.';
      const d=r.devices[Number(v)],format=$('#usbMode').value==='create',confirmation=$('#usbConfirm').value.trim().toUpperCase();
      if(updateDisk!==null&&(format||d.disk!==updateDisk))return $('#usbNote').textContent='Mise à jour sans formatage uniquement.';
      if(confirmation!==(format?'EFFACER DISQUE ':'PREPARER DISQUE ')+d.disk)return $('#usbNote').textContent='Confirmation incorrecte.';
      if(!format&&!d.ventoy)return $('#usbNote').textContent='Ventoy absent. Choisissez Créer et formater.';
      if(format&&!confirm('EFFACER TOUT LE DISQUE '+d.disk+' : '+d.model+' ('+(d.size/1e9).toFixed(1)+' Go) ?'))return;
      try{$('#usbStart').disabled=true;await api('usbPrepare',{disk:d.disk,identity:d.identity,confirm:confirmation,format});usbProgress();}
      catch(e){$('#usbNote').textContent=e.message;$('#usbStart').disabled=false;}
    };
  }catch(e){error(e);}
}
async function usbProgress(){
  clearTimeout(usbTimer);
  try{
    const p=await api('usbProgress'),pct=p.total?Math.round(p.done*100/p.total):(!p.running&&!p.error?100:0);
    modal('Opération USB','<div class="stack"><h3>'+esc(p.status)+'</h3><progress style="width:100%" value="'+pct+'" max="100"></progress><p>'+pct+' % · '+esc(p.current)+'</p><p class="warn">'+esc(p.error)+'</p>'+(!p.running?'<button id="usbDone" class="primary">Retour</button>':'<small>Ne retirez pas la clé. Si Windows demande une autorisation, vérifiez le disque avant de confirmer.</small>')+'</div>');
    if(p.running)usbTimer=setTimeout(usbProgress,1500);else $('#usbDone').onclick=async()=>{hide();go('media');await refreshUsb(true)};
  }catch(e){error(e);}
}
document.addEventListener('click',e=>{if(e.target.closest('#usbWizard'))usbWizard();else if(e.target.closest('#usbUpdate')&&usbState.selected)usbWizard(usbState.selected.disk);});

const usbNames=['Démarrer LUDO TechBoot','Récupération Windows','Réparation du démarrage','Test mémoire (Memtest86+)','Diagnostic matériel','Disques et partitions','Sauvegarde et clonage','Récupération de données','Antivirus hors ligne','Systèmes Linux live','Installation de systèmes','Mes images ISO','Windows Live'];
const usbFolders=['01-Studio','02-Windows-PE','03-Boot','04-RAM','05-Hardware','06-Disques','07-Clonage','08-Donnees','09-Antivirus','10-Linux','11-Windows','12-Perso','02-Windows-Live'];
function emptyUsbGroups(){return usbNames.map((title,i)=>({title,folder:usbFolders[i],files:[]}))}
let usbState={devices:[],selected:null,groups:emptyUsbGroups(),folders:[]},usbReading=false,usbError='',usbScanned=false;
const usbDescriptions=['Environnement de secours et atelier Live','Windows PE et récupération système','Chargeurs, démarrage et réparation','Tests de mémoire vive','CPU, stockage, matériel et capteurs','Partitions et gestion des disques','Sauvegardes et duplication','Récupération de fichiers et volumes','Analyse hors ligne','Distributions et systèmes live','Supports d’installation','Images personnelles','Bureaux Windows 10 et 11 de secours'];
function usbIcon(i){return '<span class="booticon" style="background-position:'+(-(i===12?1:i)*48)+'px 0"></span>'}
function usbSize(n){return (n/1e9).toFixed(1)+' Go'}
async function refreshUsb(force=false){
  if(usbReading)return;usbReading=true;
  try{
    const next=await api('usbLibrary');
    let diagnostic='';
    if(!next.devices.length){
      try{const physical=await api('usbPhysical');diagnostic=physical.devices.length?'USB physique détecté, mais partition de données non confirmée : '+physical.devices.map(d=>d.model+' ('+(d.letters||'sans lettre')+')').join(', ')+'. Aucun formatage requis pour diagnostiquer.':'';}
      catch(e){diagnostic=e.message;}
    }
    const changed=JSON.stringify(next)!==JSON.stringify(usbState)||!usbScanned||usbError!==diagnostic;
    usbState=next;usbError=diagnostic;usbScanned=true;media=next.groups;
    if((force||changed)&&['media','boot'].includes(current)&&!$('#modal').open)render();
  }catch(e){
    usbError=e.message;usbScanned=true;
    usbState={devices:[],selected:null,groups:emptyUsbGroups(),folders:[]};media=usbState.groups;
    if(['media','boot'].includes(current)&&!$('#modal').open)render();
  }finally{usbReading=false}
}
function mediaPage(){const selected=usbState.selected,n=media.reduce((v,g)=>v+g.files.length,0),ready=usbState.devices.filter(d=>d.ready);return page('Ma clé USB','<section class="panel stack usb-hero"><div class="between"><div><div class="kicker">LUDO TECHBOOT / GESTION DU SUPPORT</div><h2>'+(selected?esc(selected.label||selected.model)+' · '+esc(selected.letter):'Connectez une clé LUDO TechBoot')+'</h2><p class="muted">'+(selected?esc(selected.model)+' · '+esc(selected.fs)+' · '+usbSize(selected.free)+' libres / '+usbSize(selected.size):'Aucun fichier ISO ne sera copié sur le PC.')+'</p></div><div class="actions"><button class="primary" id="usbWizard">Créer ma clé USB</button><button id="usbScan">Actualiser</button><button id="workshopCatalogue">Catalogue atelier</button>'+btn('boot','Aperçu du menu','play')+'</div></div><label class="field">Clé de destination<select id="usbSelect"><option value="">'+(ready.length?'Sélectionner la clé':!usbScanned?'Recherche en cours…':'Aucune clé Ventoy reconnue')+'</option>'+ready.map((d,i)=>'<option value="'+i+'" '+(selected?.identity===d.identity?'selected':'')+'>'+esc(d.letter+' · '+d.model+' · '+usbSize(d.size))+'</option>').join('')+'</select></label>'+(selected?'<div class="usb-meter"><div style="width:'+Math.min(100,Math.max(0,100-100*selected.free/selected.size))+'%"></div></div><div class="actions"><button id="usbRoot">Ouvrir la clé</button><button id="usbFolders">Préparer tous les dossiers</button><button class="primary" id="usbUpdate">Mettre à jour la clé</button><button id="usbTheme">Actualiser le menu de démarrage</button><button id="usbReclassify">Reclasser Windows Live</button><button id="usbPortables">Logiciels portables</button><button id="workshopAudit">Audit intégrité</button></div><p class="muted">'+n+' image(s) sur la clé. Les ajouts se font directement dans le dossier USB choisi.</p><p class=\"muted\">'+media.filter(g=>g.files.length).length+' / '+media.length+' catégories contiennent des images. '+(usbState.menuSynced?'Les 13 catégories sont affichées au démarrage.':'Menu à synchroniser : cliquez sur Actualiser le menu de démarrage.')+'</p>'+bootModuleStatus():'<p class="amber">Sélectionnez une clé détectée. Si elle est absente, utilisez Actualiser.</p>')+(usbState.devices.filter(d=>!d.ready).map(d=>'<p class="amber">'+esc(d.letter+' · '+d.model+' : '+d.reason)+'</p>').join(''))+(usbError?'<p class="warn">'+esc(usbError)+'</p>':'')+'</section><h2 class="tpad">Catégories de démarrage</h2><div class="usb-grid">'+media.map((g,i)=>'<button data-action="iso:'+i+'" class="usb-card">'+usbIcon(i)+'<div><strong>'+esc(g.title)+'</strong><small>'+esc(usbDescriptions[i])+'</small></div><span class="usb-count">'+g.files.length+'</span></button>').join('')+'</div>'+(selected?'<h2 class="tpad">Tous les dossiers de la clé</h2><div class="usb-grid">'+usbState.folders.map((f,i)=>'<button class="usb-card" data-usb-folder="'+i+'">'+ico('folder','amber')+'<div><strong>'+esc(f)+'</strong><small>Ouvrir dans l’Explorateur</small></div></button>').join('')+'</div>':'')+'<p class="muted tpad">Les 13 catégories sont toujours accessibles. Après un ajout manuel dans l’Explorateur, actualisez le menu de démarrage.</p>');}
function iso(i){const g=media[i];if(!g)return;const sel=usbState.selected;if(g.folder==='02-Windows-PE'&&sel)return recoveryModal(g,i);modal(g.title,'<div class="stack"><div class="row">'+usbIcon(i)+'<div><h3>'+esc(g.title)+'</h3><p class="muted">'+esc(usbDescriptions[i])+'</p></div></div>'+(sel?'<p class="mono">'+esc(sel.letter+'/ISO/'+g.folder)+'</p><div class="actions"><button class="primary" id="usbPick" data-category="'+i+'">Ajouter des ISO sur la clé</button><button id="usbOpenCategory" data-category="'+i+'">Ouvrir ce dossier</button></div>':'<p class="amber">Aucune clé sélectionnée. Connectez la clé puis ouvrez Ma clé USB.</p>'+btn('media','Ma clé USB','usb','primary'))+(g.files.map((f,j)=>'<div class="panel"><p class="pre">'+esc(f.file.split('/').pop())+'</p><small>'+usbSize(f.size)+'</small> '+btn('hash:'+i+':'+j,'SHA-256','shield')+'<p class="mono" style="overflow-wrap:anywhere" id="hash'+j+'"></p></div>').join('')||'<p class="muted">Dossier vide. Ajoutez vos fichiers ISO, WIM, IMG ou VHD.</p>')+'<small>La copie ne garantit pas la compatibilité au démarrage.</small></div>')}
function importPanel(i){iso(i)}
function uploadImage(i){iso(i)}
function boot(){return '<section class="boot boot-premium"><div class="boothead">'+art(6)+'<strong>S.O.S INFO LUDO</strong><span> LUDO TechBoot '+esc(info.version)+'</span><span class="tag">Aperçu USB</span>'+btn('return','Fermer','x','')+'</div><div class="boot-content"><div class="boot-main"><h2>Menu de démarrage</h2><div class="bootlist">'+media.map((g,i)=>'<button data-boot="'+i+'" data-action="iso:'+i+'" class="'+(i===bootIndex?'hover':'')+'">'+usbIcon(i)+'<span>'+esc(g.title)+'</span><span class="count">'+(g.files.length?g.files.length+' image(s)':'Vide')+'</span>'+ico('go')+'</button>').join('')+'</div></div><aside class="boot-side"><div class="kicker">ATELIER TECHNIQUE</div><h2>Démarrage multi-OS</h2><p>'+ (usbState.selected?esc(usbState.selected.label||usbState.selected.letter)+' · '+media.reduce((a,g)=>a+g.files.length,0)+' images':'Aucune clé sélectionnée')+'</p><div class="boot-help"><kbd>F2</kbd><span>Parcourir les disques</span><kbd>F3</kbd><span>Liste / arborescence</span><kbd>F4</kbd><span>Démarrage local</span><kbd>F5</kbd><span>Outils Ventoy</span><kbd>F7</kbd><span>Graphique / texte</span></div><p class="muted">ISO · WIM · IMG · VHD</p><p class="muted">Les catégories vides restent visibles. Échap ouvre le menu Ventoy natif.</p>'+btn('media','Ma clé USB','usb','primary')+'</aside></div><div class="actions"><kbd>↑ ↓</kbd> Naviguer <kbd>Entrée</kbd> Ouvrir <kbd>Échap</kbd> Retour '+btn('alliso','F3 · Liste complète','list','')+'</div></section>'}
document.addEventListener('change',async e=>{if(e.target.id!=='usbSelect'||e.target.value==='')return;try{const d=usbState.devices.filter(x=>x.ready)[Number(e.target.value)];usbState=await api('usbSelect',{identity:d.identity});media=usbState.groups;render()}catch(e){error(e)}});
document.addEventListener('click',async e=>{const b=e.target.closest('button');if(!b)return;const id=b.id,folder=b.dataset.usbFolder;if(!['usbScan','usbRoot','usbFolders','usbTheme','usbPick','usbOpenCategory'].includes(id)&&folder===undefined)return;try{if(id==='usbScan')return await refreshUsb(true);const sel=usbState.selected;if(!sel)throw Error('Sélectionnez une clé.');let data={identity:sel.identity};if(id==='usbRoot'||id==='usbOpenCategory'||folder!==undefined){data.relative=id==='usbRoot'?'':id==='usbOpenCategory'?'ISO/'+media[Number(b.dataset.category)].folder:usbState.folders[Number(folder)];return await api('usbOpen',data)}if(id==='usbFolders'){await api('usbFolders',data);await refreshUsb(true);toast('Tous les dossiers sont prêts.');return}if(id==='usbTheme'){if(!confirm('Appliquer le nouveau thème sur '+sel.letter+' sans formater ? Une sauvegarde de la configuration Ventoy sera conservée.'))return;await api('usbTheme',data);return usbProgress()}if(id==='usbPick'){data.category=media[Number(b.dataset.category)].folder;b.disabled=true;try{if(await api('usbPick',data))usbProgress()}finally{b.disabled=false}}}catch(e){error(e)}});
setInterval(()=>{if(!quit&&['media','boot'].includes(current)&&!$('#modal').open&&!document.querySelector('#usbSelect:focus'))refreshUsb().catch(()=>{})},10000);
setTimeout(()=>refreshUsb().catch(()=>{}),300);

function recoveryModal(g,i){
  modal('Récupération Windows','<div class="stack"><p>Images WinRE distinctes des bureaux Windows Live. Importez uniquement des images de récupération authentiques.</p>'+['Windows-10','Windows-11'].map(v=>{const folder=g.folder+'/'+v,files=g.files.filter(f=>f.file.startsWith('ISO/'+folder+'/'));return '<section class="panel stack"><h3>'+esc(v.replace('-',' '))+'</h3><div class="actions"><button class="primary" data-recovery-pick="'+folder+'">Ajouter un WIM</button><button data-recovery-open="'+folder+'">Ouvrir le dossier</button></div>'+(files.map(f=>'<p class="mono">'+esc(f.file.split('/').pop())+' · '+usbSize(f.size)+'</p>').join('')||'<p class="muted">Aucune image WinRE importée.</p>')+'</section>'}).join('')+'<p class="muted">Les autres images existantes dans cette catégorie restent conservées :</p>'+g.files.filter(f=>!f.file.includes('/Windows-10/')&&!f.file.includes('/Windows-11/')).map(f=>'<p>'+esc(f.file)+'</p>').join('')+'</div>');
}
async function portableModal(){
  const sel=usbState.selected;if(!sel)return;
  try{const items=await api('usbPortables',{identity:sel.identity});
    const categories=[...new Set(items.map(x=>x.category||'Logiciels personnels'))];
    const catalogue=categories.map(c=>'<div class="kicker">'+esc(c)+'</div>'+items.filter(x=>(x.category||'Logiciels personnels')===c).map(x=>'<div class="panel between"><div><strong>'+esc(x.name)+'</strong><p>'+esc(x.description||'Logiciel portable')+'</p><p class="mono muted">'+esc(x.executable)+'</p></div><span class="'+(x.ready?'ok':'amber')+'">'+(x.ready?'Présent':'Absent')+'</span></div>').join('')).join('');
    modal('Logiciels portables','<div class="stack"><p>'+items.filter(x=>x.ready).length+' logiciel(s) présent(s) sur '+esc(sel.letter)+'. Présence des fichiers, pas validation complète WinPE.</p><div class="actions"><button class="primary" id="usbImportPortable">Ajouter un dossier portable</button><button data-recovery-open="../Outils-portables">Ouvrir les outils</button></div><p class="muted">Sélectionnez l’EXE principal : son dossier dédié complet sera copié directement sur la clé, sans écrasement.</p>'+catalogue+'</div>');
  }catch(e){error(e)}
}
async function workshopModal(){
  try{
    const r=await api('workshopCatalogue'),items=r.entries;
    const states={kit:'Intégré au kit','kit-missing':'Fichier manquant',manual:'Éditeur / licence','static-reviewed':'Contrôlé · test Live requis',review:'Contrôle à reprendre',received:'Reçu · contrôle requis',error:'Téléchargement échoué',pending:'À acquérir'};
    const groups=[...new Set(items.map(x=>x.category))].sort((a,b)=>a.localeCompare(b,'fr'));
    const count=s=>items.filter(x=>x.state===s).length;
    const confirmed=items.filter(x=>x.onUsb).length;
    const tested=items.filter(x=>x.qa?.winpe10==='pass'&&x.qa?.winpe11==='pass').length;const qaLabel=s=>({pass:'Réussi',partial:'Partiel',fail:'Échec',help:'Aide uniquement','not-tested':'Non testé'})[s]||'Non testé';
    modal('Catalogue atelier · '+items.length+' références','<div class="stack"><div class="panel"><div class="kicker">État réel du catalogue</div><h3>'+count('kit')+' au kit · '+count('static-reviewed')+' contrôlés · '+count('received')+' reçus</h3><p class="muted">'+(r.usb?confirmed+' présents sur '+esc(r.usb):'Aucune clé sélectionnée')+' · '+count('manual')+' auprès des éditeurs</p><p>'+tested+' tests fonctionnels réussis dans les deux Live (portée limitée).</p><p>Le contrôle des fichiers ne certifie pas la compatibilité WinPE. Les références en attente ne sont pas incluses automatiquement.</p></div><div class="actions"><button id="workshopRefresh">Actualiser les statuts</button></div><label class="field">Rechercher<input id="workshopSearch" placeholder="Nom, catégorie, fonction"></label><label class="field">Catégorie<select id="workshopCategory"><option value="">Toutes</option>'+groups.map(g=>'<option>'+esc(g)+'</option>').join('')+'</select></label><label class="field">État<select id="workshopState"><option value="">Tous</option><option value="kit">Intégrés au kit</option><option value="static-reviewed">Contrôlés</option><option value="received">Reçus</option><option value="pending">À acquérir</option><option value="manual">Éditeurs / licences</option><option value="error">Erreurs</option><option value="review">À revoir</option><option value="kit-missing">Fichiers manquants</option><option value="usb">Présents sur la clé</option></select></label><p class="muted" id="workshopCount"></p><div id="workshopResults" class="stack"></div></div>');
    function show(){
      const q=$('#workshopSearch').value.toLocaleLowerCase('fr').trim(),cat=$('#workshopCategory').value,state=$('#workshopState').value;
      const shown=items.filter(x=>(!cat||x.category===cat)&&(!state||(state==='usb'?x.onUsb:x.state===state))&&(!q||(x.id+' '+x.category+' '+x.description).toLocaleLowerCase('fr').includes(q)));
      $('#workshopCount').textContent=shown.length+' référence(s) affichée(s)';
      $('#workshopResults').innerHTML=groups.map(g=>{const list=shown.filter(x=>x.category===g);return list.length?'<div class="kicker">'+esc(g)+' · '+list.length+'</div>'+list.map(x=>'<div class="panel between"><div><strong>'+esc(x.id)+'</strong><p>'+esc(x.description)+'</p><small class="muted">'+esc(x.scope)+'</small>'+(x.qa?'<p class="muted">Live 10 : '+esc(qaLabel(x.qa.winpe10))+' · Live 11 : '+esc(qaLabel(x.qa.winpe11))+' — '+esc(x.qa.test)+'</p>':'')+'</div><div class="stack"><span class="'+(x.state==='kit'?'ok':'amber')+'">'+esc(states[x.state]||x.state)+'</span>'+(x.onUsb?'<small class="ok">Sur la clé</small>':'')+(x.page?'<button data-workshop-source="'+esc(x.id)+'">Source officielle</button>':'')+'</div></div>').join(''):''}).join('')||'<p>Aucun résultat.</p>';
    }
    $('#workshopSearch').oninput=show;$('#workshopCategory').onchange=show;$('#workshopState').onchange=show;$('#workshopRefresh').onclick=workshopModal;show();
  }catch(e){error(e)}
}
async function workshopAuditModal(save=false){
  const selected=usbState.selected;if(!selected)return;
  if(save&&!confirm('Enregistrer un nouveau rapport d’intégrité dans Rapports sur '+selected.letter+' ?'))return;
  try{
    modal('Audit intégrité','<div class="stack"><h3>Vérification SHA-256 en cours</h3><p>Vérification du pack Live, des modules Ventoy et des portables du kit. Ne retirez pas la clé.</p></div>');
    const r=await api('workshopAudit',{identity:selected.identity,export:save?'yes':'no'}),a=r.result;
    modal('Audit intégrité','<div class="stack"><div class="panel"><h3 class="'+(a.issues?'amber':'ok')+'">'+a.verified+' fichier(s) conformes · '+a.issues+' anomalie(s)</h3><p>'+esc(a.drive)+' · '+a.images+' image(s) · '+a.portableCount+' portable(s) détecté(s)</p><p>'+esc(a.note)+'</p>'+(r.saved?'<p class="ok">Rapport : '+esc(r.saved)+'</p>':'')+'</div><div class="actions"><button id="workshopAuditSave" class="primary">Enregistrer le rapport</button></div>'+a.items.map(x=>'<div class="panel between"><div><strong>'+esc(x.path)+'</strong><p class="muted">'+esc(x.type)+'</p></div><span class="'+(x.state==='verified'?'ok':'amber')+'">'+esc(({verified:'Conforme',missing:'Absent',different:'Différent',unreadable:'Illisible','source-missing':'Source absente'})[x.state]||x.state)+'</span></div>').join('')+'</div>');
  }catch(e){error(e)}
}
document.addEventListener('click',async e=>{const b=e.target.closest('button');if(!b)return;if(b.id==='workshopCatalogue')return workshopModal();if(b.id==='workshopAudit')return workshopAuditModal();if(b.id==='workshopAuditSave')return workshopAuditModal(true);if(b.dataset.workshopSource){try{await api('workshopSource',{id:b.dataset.workshopSource})}catch(err){error(err)}}});
document.addEventListener('click',async e=>{const b=e.target.closest('button');if(!b)return;const sel=usbState.selected;
  if(!sel)return;const data={identity:sel.identity};
  try{
    if(b.id==='usbReclassify'){if(!confirm('Déplacer uniquement les images LUDO TechBoot Live identifiées vers Windows Live, sans écraser ni supprimer de fichiers ?'))return;const count=await api('usbReclassify',data);await refreshUsb(true);toast(count+' image(s) reclassée(s). Appliquez le nouveau thème.');}
    else if(b.id==='usbPortables')await portableModal();
    else if(b.id==='usbImportPortable'){if(await api('usbImportPortable',data))usbProgress();}
    else if(b.dataset.recoveryPick){if(await api('usbPick',{...data,category:b.dataset.recoveryPick}))usbProgress();}
    else if(b.dataset.recoveryOpen){const folder=b.dataset.recoveryOpen; if(folder==='../Outils-portables')await api('usbOpen',{...data,relative:'Outils-portables'});else await api('usbOpen',{...data,relative:'ISO/'+folder});}
  }catch(e){error(e)}
});



