'use strict';
const $=q=>document.querySelector(q);
const esc=v=>String(v??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const clean=v=>String(v).normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase();
const paths={
 home:'M3 11 12 3 21 11V21H15V14H9V21H3Z',tools:'M3 3H10V10H3ZM14 3H21V10H14ZM3 14H10V21H3ZM14 14H21V21H14Z',
 star:'M12 2 15 9 22 10 17 15 18 22 12 18 6 22 7 15 2 10 9 9Z',ai:'M10 3Q10 12 2 13Q10 13 10 22Q11 13 19 13Q11 12 10 3ZM19 2V8M16 5H22',
 report:'M5 2H15L20 7V22H5ZM14 2V8H20M8 12H16M8 16H16',usb:'M7 8H17V20Q12 23 7 20ZM9 8V2H15V8M12 12V16M10 14H14',
 exit:'M12 2V12M6 5A9 9 0 1 0 18 5',search:'M16 16 22 22M18 10A8 8 0 1 0 2 10A8 8 0 1 0 18 10',
 go:'M9 5 16 12 9 19',back:'M20 12H4M11 5 4 12 11 19',play:'M6 3V21L21 12Z',x:'M5 5 19 19M19 5 5 19',
 chip:'M5 5H19V19H5ZM9 9H15V15H9ZM9 2V5M15 2V5M9 19V22M15 19V22M2 9H5M2 15H5M19 9H22M19 15H22',
 ram:'M2 5H22V17H2ZM6 9V13M10 9V13M14 9V13M18 9V13M6 17V20M10 17V20M14 17V20M18 17V20',
 disk:'M2 14 6 5H18L22 14V20H2ZM2 14H22M17 17H18',lock:'M5 10H19V21H5ZM8 10V7A4 4 0 0 1 16 7V10M12 14V17',
 list:'M8 6H21M8 12H21M8 18H21M3 6H4M3 12H4M3 18H4',folder:'M2 5H9L12 8H22V20H2Z',
 shield:'M12 2 21 6V12Q20 19 12 22Q4 19 3 12V6ZM8 12 11 15 16 9',
 screen:'M2 4H22V17H2ZM12 17V21M7 21H17',settings:'M4 6H11M15 6H20M4 12H7M11 12H20M4 18H13M17 18H20M11 4V8H15V4ZM7 10V14H11V10ZM13 16V20H17V16Z',
 drive:'M4 5H20V11H4ZM4 14H20V20H4ZM7 8H9M7 17H9',check:'M3 12 9 18 21 5',repair:'M21 7 16 11 13 8 17 3Q9 2 10 10L3 17Q1 20 5 22L14 13Q21 15 21 7Z',
};
const ico=(k,cls='')=>'<svg aria-hidden="true" class="'+cls+'" viewBox="0 0 24 24" fill="'+(k==='play'?'currentColor':'none')+'" stroke="currentColor" stroke-linecap="round" stroke-linejoin="round" stroke-width="1.8"><path d="'+(paths[k]||paths.tools)+'"/></svg>';
const btn=(a,t,i='',cls='secondary')=>'<button class="'+cls+'" data-action="'+esc(a)+'">'+(i?ico(i):'')+'<span>'+esc(t)+'</span></button>';
const art=n=>'<div class="art a'+n+'" aria-hidden="true"></div>';
const line=(k,v)=>'<div class="block"><strong>'+esc(k)+'</strong><span>'+esc(v||'Non vérifié')+'</span></div>';
const option=(a,i,t,s='')=>'<button class="option" data-action="'+esc(a)+'">'+ico(i,'cyan')+'<span>'+esc(t)+(s?'<small>'+esc(s)+'</small>':'')+'</span>'+ico('go')+'</button>';
const localTime=t=>new Date(t).toLocaleString('fr-FR');
const savePref=(key,val)=>{try{localStorage.setItem(key,JSON.stringify(val))}catch{}};
const pref=(key,def)=>{try{return JSON.parse(localStorage.getItem(key))??def}catch{return def}};
const nav=[['home','Accueil','home'],['tools','Tous les outils','tools'],['favorites','Favoris','star'],['guide','Assistant IA','ai'],['report','Rapports','report'],['media','Clé USB','usb']];
const foot=[['boot','Menu de démarrage','list'],['settings','Réglages','settings'],['quit','Quitter','exit']];
const groups=['Matériel','Réparation Windows','Disques','Récupération','Clonage','Antivirus'];
const groupsBoot=[4,1,5,7,6,8];
const natives={rescuepe:'Console de secours LUDO TechBoot',system:'Informations système',events:'Journaux Windows',tasks:'Gestionnaire des tâches',devices:'Gestionnaire de périphériques',monitor:'Moniteur de ressources',directx:'Diagnostic DirectX',reliability:'Historique de fiabilité',volumes:'Gestion des disques',files:'Explorateur de fichiers',sound:'Réglages audio',settings:'Panneau de configuration',perf:'Analyseur de performances',display:'Affichage',hardware:'HardInfo',gparted:'GParted',disks:'Disques GNOME',testdisk:'TestDisk',photo:'PhotoRec'};
const guides=[
 ['Windows ne démarre plus','tools','Vérifier si le disque système apparaît dans le micrologiciel.','Si les données sont essentielles, vérifier leur sauvegarde avant de poursuivre.','Depuis la clé, choisir Récupération Windows puis le support adapté. Examiner les options de réparation sans réinstaller.'],
 ['Le PC est lent','chip','Lancer le relevé matériel et contrôler la place disponible.','Observer le processeur, la mémoire et le disque pendant le ralentissement.','Comparer au repos et en charge. Une occupation ponctuelle ne suffit pas pour conclure.'],
 ['Le PC plante ou redémarre','ram','Noter les circonstances et le code d’arrêt. Examiner les journaux.','Contrôler la ventilation, les températures disponibles et les branchements hors tension.','Prévoir un test mémoire autonome sur la clé. Un inventaire RAM ne valide pas les barrettes.'],
 ['Des fichiers ont disparu','folder','Suspendre les écritures sur le disque concerné. Vérifier les sauvegardes.','En cas de bruits ou de déconnexions, arrêter les essais et envisager une récupération spécialisée.','Travailler sur une copie si possible. Restaurer les fichiers sur un autre disque.'],
 ['Je soupçonne un virus','shield','Isoler le poste du réseau et éviter de saisir des identifiants.','Utiliser un support de secours à jour préparé depuis une machine saine.','Examiner le rapport avant toute mise en quarantaine. Prévenir le client.'],
 ['Je remplace un disque','drive','Repérer précisément la source, la destination et les sauvegardes.','Vérifier les capacités et recueillir l’accord du client avant le clonage.','Démarrer sur le clone seul pour valider la copie. Conserver la source intacte.']
];
let imported=false, info={},media=[],scan=null,before=null,busy=false,current='home',last='home',bootIndex=0,interval,toastTimeout,quit=false,reply='',model='',question='',chosen=-1,bootReturn='home';
let favorites=pref('fav',[]),manual={},draft={ref:'',client:'',symptom:'',notes:'',parts:'',hours:'',rate:''};
function nextRef(){
 const d=new Date();const code=crypto.getRandomValues(new Uint32Array(1))[0].toString(16).padStart(8,'0').toUpperCase();
 return 'RS-'+d.getFullYear()+String(d.getMonth()+1).padStart(2,'0')+String(d.getDate()).padStart(2,'0')+'-'+code;
}
draft.ref=nextRef();
function qrBlock(){
 const svg=dossierQR(draft.ref);
 return svg?'<div class="row">'+svg+'<div><strong>QR du dossier</strong><small style="display:block">Référence seule, sans coordonnées du client.</small></div></div>':'<small>Pour le QR, utilisez 1 à 48 lettres sans accent, chiffres, points ou tirets.</small>'
}
let testIndex=-1,pressed=new Set();
async function api(k,data={}){
 const res=await fetch('./'+k,{method:'POST',headers:{'X-Rescue':'local','Content-Type':'application/json'},body:JSON.stringify(data)});
 const r=await res.json();
 if(!res.ok)throw Error(r.error||'Session terminée. Relancer LUDO TechBoot.');
 return r.value;
}
function toast(v){clearTimeout(toastTimeout);$('#toast').textContent=v;$('#toast').style.display='block';toastTimeout=setTimeout(()=>$('#toast').style.display='none',4500)}
function modal(t,html){let d=$('#modal');d.innerHTML='<div class="between"><h2>'+esc(t)+'</h2>'+btn('close','Fermer','x','')+'</div>'+html;if(!d.open)d.showModal()}
function hide(){if($('#modal').open)$('#modal').close()}
function error(e){toast(e.message||'Action indisponible')}
function page(title,body,sub='Atelier PC'){return '<section class="page"><div class="kicker">'+esc(sub)+'</div><h1>'+esc(title)+'</h1>'+body+'</section>'}
function navbar(){
 for(const [sel,items] of [['#nav',nav],['#footnav',foot]])$(sel).innerHTML=items.map(([a,t,i])=>'<button title="'+esc(t)+'" data-action="'+a+'" class="'+(current===a?'active':'')+'">'+ico(i,i==='ai'?'purple':i==='exit'?'red':'')+'<span>'+esc(t)+'</span></button>').join('');
 $('#mode').innerHTML=ico(info.live?'usb':'screen')+(info.live?'Session live':info.win?'Windows':'Linux');
 $('#status').innerHTML=(scan?[['chip',scan.cpu],['ram',Number(scan.ram).toLocaleString('fr-FR')+' Go'],['screen',scan.gpu.join(' · ')||'GPU non vérifié']]:[['chip','Inventaire à lancer'],['report','v'+info.version]]).map(([k,v])=>'<span>'+ico(k)+esc(v)+'</span>').join('')+'<span>'+ico('lock')+'Diagnostic en lecture seule</span>';
}
function quick(){return '<button class="primary" data-action="scan" '+(busy?'disabled':'')+'>'+ico('play')+(busy?'Relevé en cours…':scan?'Actualiser le bilan':'Diagnostic rapide')+'</button>'}
function statusRows(){
 const drives=scan?.drives||[],warn=drives.some(d=>d.alert),known=drives.length&&drives.every(d=>d.health!=='Non vérifié');
 const row=(i,t,v,c)=>'<div class="metric">'+ico(i)+esc(t)+'<strong class="'+(c||'muted')+'">'+esc(v)+'</strong></div>';
 return row('chip','Processeur',scan?.cpu?(scan.threads||'?')+' threads':'À relever',scan?.cpu?'cyan':'')+row('ram','Mémoire vive',scan?Number(scan.ram).toLocaleString('fr-FR')+' Go':'À relever',scan?'cyan':'')+row('disk','État des disques',!scan?'À vérifier':warn?'Alerte':known?'État signalé normal':'Non vérifié',warn?'amber':known?'ok':'');
}
function home(){
 return '<div class="home"><section class="hero"><div class="kicker">'+ico('ai')+'Assistant IA</div><h1>Quelle est la panne ?</h1><div class="actions">'+quick()+btn('guide','Choisir un symptôme','list')+'</div></section><div class="workarea"><section class="shortcuts"><h2>Outils d’intervention</h2><div class="tiles">'+groups.map((g,i)=>'<button data-action="group:'+i+'" class="tile">'+art(i)+'<span>'+esc(g)+'</span></button>').join('')+'</div></section><section class="summary"><div class="between"><h2>Bilan du PC</h2><span class="tag">'+(busy?'En cours':scan?(imported?'Importé':'Relevé local'):'En attente')+'</span></div>'+art(7)+'<div>'+statusRows()+'</div>'+btn(scan?'details':'report',scan?'Consulter le bilan':'Préparer le rapport','report')+'</section></div></div>'
}
function gauge(title,value){return '<div class="between"><span>'+esc(title)+'</span><b>'+value+' %</b></div><div class="bar"><div style="width:'+value+'%" class="'+(value>=90?'warn':'')+'"></div></div>'}
function meter(r){return gauge('Charge CPU',r.cpuLoad)+gauge('Mémoire utilisée',r.ramLoad)+'<small>'+r.ramFree+' Go de mémoire disponible · démarré depuis '+Math.floor(r.uptime/3600)+' h '+Math.floor((r.uptime%3600)/60)+' min</small>'}
function inventory(r){
 return line('Système',r.os)+line('Machine',[r.maker,r.model].filter(Boolean).join(' '))+line('Carte mère',r.board)+line('Démarrage',[r.firmware,r.bios].filter(Boolean).join(' · '))+line('Secure Boot',r.secure)+line('Processeur',r.cpu)+line('Mémoire',r.ram+' Go utilisables')+line('Graphique',r.gpu.join(', '))+line('Batterie',r.battery?r.battery.level+' % · '+(r.battery.plugged?'sur secteur':'autonome'):'Aucune donnée')+line('Réseau actif',r.links.map(a=>a.name+(a.speed>0?' · '+a.speed+' Mb/s':'')).join(', '))+line('Températures',r.temperatures.map(a=>a.join(' ')+' °C').join(', '));
}
function disks(r){
 return (r.drives.length?r.drives.map(d=>line(d.name+' · '+d.size+' Go',d.health+' · '+d.source)).join(''):'<p class="amber">État physique non vérifié. Les droits ou le pilote peuvent limiter la lecture.</p>')+r.volumes.map(v=>line(v.name+' · '+v.fs,v.free+' Go libres sur '+v.size+' Go')+gauge('Espace occupé',v.pct)).join('')+(r.volumes.length?'':'<p class="muted">Aucun volume local accessible. Aucun montage automatique par l’atelier.</p>');
}
function details(){
 if(!scan)return page('Diagnostic rapide','<div class="panel"><p>Inventaire local, utilisation des ressources et état des disques si disponible. Aucun test de charge, aucune réparation.</p>'+quick()+'</div>');
 return page('Bilan du PC','<div class="actions space">'+quick()+btn('report','Rapport client','report')+btn('before','Marquer comme état initial','star')+'</div><p class="muted space">'+localTime(scan.time)+' · Le relevé identifie le matériel. Il ne valide ni la stabilité ni l’intégrité des composants.</p>'+scan.notices.map(n=>'<p class="amber">'+esc(n)+'</p>').join('')+'<div class="grid tpad"><div class="panel"><h2>Matériel détecté</h2>'+inventory(scan)+'</div><div class="stack"><div class="panel"><h2>'+(imported?'Activité enregistrée · import':'Activité en direct')+'</h2><div id="metrics">'+meter(scan)+'</div></div><div class="panel"><h2>Stockage</h2>'+disks(scan)+'</div></div></div>');
}
async function runScan(){
 if(busy)return;if(imported&&!confirm('Remplacer le relevé importé par celui de ce PC ?'))return;busy=true;render();
 try{scan=await api('scan');imported=false;if(['home','details'].includes(current))go('details');else toast('Relevé terminé.')}
 finally{busy=false;render()}
}
function catalog(){
 return [['details','Bilan matériel','chip'],['pixels','Test des pixels et des couleurs','screen'],['keyboard','Test du clavier','tools'],['audio','Test audio gauche et droite','play'],['guide','Diagnostic par symptôme','ai'],['report','Dossier et devis estimatif','report'],['media','Images et empreintes SHA-256','usb'],['boot','Aperçu du menu USB','list'],...info.tools.map(k=>['tool:'+k,natives[k],'screen']),...media.map((m,i)=>['iso:'+i,m.title+' · USB','usb'])];
}
function listTools(q='',favOnly=false){
 return catalog().filter(([a,t])=>(!favOnly||favorites.includes(a))&&clean(t).includes(clean(q))).map(([a,t,i])=>'<div class="row"><button class="option grow" data-action="'+a+'">'+ico(i,'cyan')+esc(t)+ico('go')+'</button><button aria-label="Favori" title="Favori" class="'+(favorites.includes(a)?'amber':'muted')+'" data-action="fav:'+a+'">'+ico('star')+'</button></div>').join('')||'<p class="muted">Aucun résultat. Ajoute un favori avec l’étoile dans Tous les outils.</p>';
}
function tools(fav=false){return page(fav?'Favoris':'Tous les outils','<div class="stack"><input type="search" id="query" placeholder="Filtrer les outils et les catégories USB" aria-label="Rechercher"><div class="grid" id="results">'+listTools('',fav)+'</div></div>')}
function group(index){
 const sets=[['rescuepe','system','tasks','monitor','directx','devices','hardware','sound','display'],['rescuepe','events','reliability','devices','system','settings'],['volumes','disks','gparted'],['files','photo','testdisk'],['files','disks'],['events']];
 const tip=['Identifier les composants et vérifier les périphériques. Pour la mémoire, prévoir aussi un démarrage sur Memtest86+.','Examiner les journaux et confirmer la sauvegarde avant une réparation. WinPE se charge depuis la clé.','Vérifier la santé du support avant toute modification des partitions.','En cas de perte de données, suspendre les écritures et travailler sur une copie.','Comparer les modèles et capacités des deux disques. Un clonage peut écraser la destination.','La recherche hors ligne nécessite un support antivirus préparé et à jour. Aucun antivirus n’est exécuté par cette page.'];
 const local=sets[index].filter(k=>info.tools.includes(k)).map(k=>option('tool:'+k,'screen',natives[k],'Outil du système'));
 if(index===0)local.push(option('pixels','screen','Test des pixels'),option('keyboard','tools','Test du clavier'),option('audio','play','Test stéréo'));
 return page(groups[index],'<div class="grid"><section class="panel stack"><div class="row">'+art(index)+'<h2>Depuis ce poste</h2></div>'+option('details','chip','Bilan du PC')+local.join('')+'</section><section class="panel stack"><h2>Intervention</h2><p>'+esc(tip[index])+'</p>'+option('iso:'+groupsBoot[index],'usb',media[groupsBoot[index]].title,'Consulter les supports à démarrer')+option('guide','ai','Parcours guidé')+option('report','report','Noter le résultat')+'</section></div>');
}
function guide(){
 const g=guides[chosen];
 return page('Quelle est la panne ?','<div class="grid"><div class="stack">'+guides.map((item,i)=>option('sym:'+i,item[1],item[0])).join('')+'</div><div class="panel stack">'+(g?'<h2>'+esc(g[0])+'</h2><ol>'+g.slice(2).map(s=>'<li>'+esc(s)+'</li>').join('')+'</ol><div class="actions">'+btn('symReport','Ajouter au dossier','report')+btn('details','Bilan matériel','chip')+'</div>':'<h2>Parcours guidé</h2><p>Choisissez le symptôme. Les vérifications proposées sont disponibles hors connexion, sans modèle IA.</p>')+'<hr><h3>Assistant IA local</h3><p class="muted">Ollama facultatif. Seul le texte saisi est transmis à son service local. Aucune commande ne sera exécutée.</p><textarea id="question" maxlength="1500" placeholder="Décrire le problème sans donnée client…">'+esc(question)+'</textarea><div id="models">'+(model?'<small>'+esc(model)+'</small>':btn('models','Détecter les modèles locaux','ai'))+'</div>'+btn('ask','Demander un avis','ai','primary')+'<p class="pre" id="answer">'+esc(reply)+'</p></div></div>','Diagnostic guidé');
}
async function models(){
 const box=$('#models');box.textContent='Recherche locale…';const list=await api('models');
 if(!box.isConnected)return;model=list[0]||'';
 box.innerHTML=list.length?'<select id="model" aria-label="Modèle local">'+list.map(s=>'<option>'+esc(s)+'</option>').join('')+'</select>':'<p class="amber">Aucun modèle local disponible. Démarrez Ollama avec un modèle déjà installé.</p>'+btn('models','Réessayer');
}
async function ask(){
 if(!model){await models();if(!model||current!=='guide')return}
 if(!question.trim())return toast('Décrivez le symptôme.');
 const box=$('#answer'),b=$('[data-action="ask"]');b.disabled=true;box.textContent='Réflexion locale…';
 try{const answer=await api('help',{model,text:question});if(box.isConnected){reply=answer;box.textContent=answer}}catch(e){box.textContent=e.message}finally{b.disabled=false}
}
function keyFields(){
 return [['ref','N° de dossier'],['client','Client ou initiales'],['symptom','Symptôme rapporté'],['notes','Travaux et recommandations'],['parts','Pièces et frais (€)'],['hours','Temps (h)'],['rate','Tarif horaire (€)']];
}
function estimate(){return (+draft.parts||0)+(+draft.hours||0)*(+draft.rate||0)}
const euros=x=>Number(x).toLocaleString('fr-FR',{style:'currency',currency:'EUR'});
function report(){
 const fields=keyFields().map(([k,t],i)=>'<label class="field">'+esc(t)+(i===2||i===3?'<textarea data-field="'+k+'" maxlength="3000">'+esc(draft[k])+'</textarea>':'<input data-field="'+k+'" '+(i>=4?'type="number" step="0.01" min="0" max="1000000"':'maxlength="120"')+' value="'+esc(draft[k])+'">')+'</label>');
 return page('Rapport d’intervention','<p class="muted space">'+(imported?'Bilan importé. ':'')+'Dossier en mémoire. Exportez-le avant de fermer ou d’actualiser. Aucun envoi automatique.</p><div class="grid"><section class="panel"><h2>Dossier client</h2>'+fields[0]+'<div id="qrBlock" class="space">'+qrBlock()+'</div>'+fields.slice(1,4).join('')+'<div class="actions">'+btn('print','Imprimer / PDF','report','primary')+btn('export','Exporter JSON','drive')+btn('import','Ouvrir JSON','folder')+'<input id="import" type="file" accept=".json" hidden></div></section><div class="stack"><section class="panel"><h2>Bilan joint</h2><p>'+(scan?'Relevé du '+esc(localTime(scan.time)):'Aucun relevé joint.')+'</p>'+Object.entries(manual).map(a=>line(...a)).join('')+(before?'<p class="cyan">État initial conservé pour comparaison.</p>':'')+'<div class="actions">'+quick()+btn('details','Bilan','chip')+'</div></section><section class="panel"><h2>Estimation indicative</h2>'+fields.slice(4).join('')+'<div class="between"><strong>Total estimé</strong><h2 class="cyan" id="amount">'+esc(euros(estimate()))+'</h2></div><small>À valider dans votre logiciel de devis. Aucun document fiscal émis.</small></section><div class="actions">'+btn('mail','Brouillon de message','report')+btn('reset','Nouveau dossier','x','danger')+'</div></div></div>');
}
function printable(){
 const snap=(r,t)=>r?'<h2>'+esc(t)+' · '+esc(localTime(r.time))+'</h2>'+inventory(r)+line('Charge CPU',r.cpuLoad+' %')+line('Mémoire utilisée',r.ramLoad+' %')+r.drives.map(d=>line(d.name,d.health)).join('')+(r.drives.length?'':line('État des disques','Non vérifié'))+r.volumes.map(v=>line(v.name,v.free+' Go libres sur '+v.size+' Go')).join('')+r.notices.map(n=>'<p>'+esc(n)+'</p>').join(''):'';
 return '<div class="between printtop"><div><strong>S.O.S INFO LUDO · Boulogne-sur-Mer</strong><h1>Rapport d’intervention</h1></div>'+dossierQR(draft.ref)+'</div>'+line('Dossier',draft.ref||'—')+line('Client',draft.client||'—')+line('Édition',new Date().toLocaleDateString('fr-FR'))+'<h2>Symptôme</h2><p>'+esc(draft.symptom)+'</p>'+snap(before,'État initial')+snap(scan,'Relevé actuel')+(!scan?'<p>Sans relevé automatique.</p>':'')+'<h2>Vérifications manuelles</h2>'+(Object.entries(manual).map(a=>line(...a)).join('')||'Aucune consignée.')+'<h2>Travaux et recommandations</h2><p>'+esc(draft.notes)+'</p>'+(estimate()?'<section><h2>Estimation indicative</h2>'+line('Pièces et frais',euros(draft.parts))+line('Travail',(draft.hours||0)+' h × '+euros(draft.rate))+line('Total estimé',euros(estimate()))+'</section>':'')+'<br><small>Relevé ponctuel. Un composant détecté n’est pas nécessairement fonctionnel. Document technique sans valeur de facture ni de devis.</small>';
}
function download(name,data,type){
 const url=URL.createObjectURL(new Blob([data],{type})),a=document.createElement('a');a.href=url;a.download=name;a.click();setTimeout(()=>URL.revokeObjectURL(url),20000)
}
function exportCase(){
 download('SOS-intervention-'+Date.now()+'.json',JSON.stringify({format:'SOS-1',draft,manual,before,scan},null,2),'application/json');
}
function validSnapshot(r){
 if(r===null)return true;
 return r&&typeof r.time==='string'&&Number.isFinite(Date.parse(r.time))&&['drives','gpu','volumes','temperatures','links','notices'].every(k=>Array.isArray(r[k]))&&r.temperatures.every(Array.isArray)&&[r.cpuLoad,r.ramLoad,...r.volumes.map(v=>v.pct)].every(n=>Number.isFinite(n)&&n>=0&&n<=100)&&r.drives.every(d=>d&&typeof d.name==='string')&&r.links.every(d=>d&&typeof d.name==='string');
}
async function loadCase(f){
 if(!f||busy)return;
 try{
  if(f.size>800000)throw Error();
  const r=JSON.parse(await f.text());
  if(r.format!=='SOS-1'||!validSnapshot(r.before)||!validSnapshot(r.scan)||!keyFields().every(([k])=>typeof r.draft[k]==='string')||!r.manual||typeof r.manual!=='object')throw Error();
  if(!['parts','rate','hours'].every(k=>Number.isFinite(+r.draft[k])&&+r.draft[k]>=0&&+r.draft[k]<=1000000))throw Error();
  if(!confirm('Remplacer le dossier en mémoire par cet export ?'))return;
  draft=Object.fromEntries(keyFields().map(([k])=>[k,r.draft[k]]));manual=r.manual;before=r.before;scan=r.scan;imported=!!scan;question='';reply='';chosen=-1;go('report');toast('Dossier importé. Le bilan correspond au poste enregistré.');
 }catch{toast('Export LUDO TechBoot invalide.')}
}
function chooser(){
 modal('Images détectées',media.flatMap((m,i)=>m.files.map(f=>option('iso:'+i,'disk',f.file,m.title))).join('')||'<p>Aucun fichier de démarrage dans le dossier ISO du kit.</p>');
}
function settings(){
 return page('Réglages','<div class="panel stack"><h2>Session locale · v'+esc(info.version)+'</h2><p>Les relevés ne modifient pas les disques. Les outils externes ont leurs propres droits. Les données du dossier restent en mémoire jusqu’à l’export ou la fermeture.</p><p>Raccourcis · Ctrl K pour rechercher, Échap pour revenir, F3 dans l’aperçu USB pour voir les images.</p><div class="actions">'+btn('full','Plein écran','screen')+btn('boot','Aperçu du démarrage','usb')+btn('emptyFav','Vider les favoris de la session','star')+'</div></div><div class="panel stack"><h2>Assistant local</h2><p>Le parcours guidé est intégré. Pour une réponse générée, démarrez Ollama avec un modèle local. Ne saisissez pas de données confidentielles.</p>'+btn('guide','Assistant IA','ai')+'</div>')
}
const tests={pixels:'Écran',audio:'Audio stéréo',keyboard:'Clavier'};
function testPage(k){
 const result='<div class="actions tpad">'+btn('manual:'+k+':1','Conforme','check','primary')+btn('manual:'+k+':0','Anomalie observée','x')+btn('manual:'+k+':2','Non testé')+'</div>';
 const body=k==='pixels'?'<p>Cliquez pour faire défiler le noir, le blanc, le rouge, le vert et le bleu. Échap pour revenir.</p>'+btn('startPixels','Afficher les aplats','screen'):k==='audio'?'<p>Réglez le son à un niveau confortable. Un signal court sera joué uniquement sur le canal choisi.</p><div class="actions">'+btn('tone:-1','Gauche','play')+btn('tone:1','Droite','play')+'</div>':'<p>Appuyez sur les touches à contrôler. Les raccourcis réservés par le système peuvent manquer. Aucune saisie n’est enregistrée dans le dossier.</p><h2 id="key">En attente</h2><p id="keys" class="muted"></p>';
 return page(tests[k],'<div class="panel">'+body+'</div><div class="panel"><h3>Résultat manuel</h3>'+result+'</div>','Tests des périphériques');
}
async function pixels(){
 if(testIndex===-1){
  try{if(!document.fullscreenElement)await document.documentElement.requestFullscreen()}catch{}
 }
 testIndex++;
 const test=$('#test');
 if(testIndex>=5){testIndex=-1;test.hidden=true;if(document.fullscreenElement)await document.exitFullscreen();return}
 test.style.background=['black','white','red','lime','blue'][testIndex];test.hidden=false;
}
async function tone(pan){
 const ctx=new AudioContext(),osc=ctx.createOscillator(),gain=ctx.createGain(),p=ctx.createStereoPanner();
 await ctx.resume();const t=ctx.currentTime;p.pan.value=pan;osc.frequency.value=510;gain.gain.setValueAtTime(0,t);gain.gain.linearRampToValueAtTime(.055,t+.025);gain.gain.linearRampToValueAtTime(0,t+.65);
 osc.connect(gain).connect(p).connect(ctx.destination);osc.onended=()=>ctx.close();osc.start(t);osc.stop(t+.68);
}
function go(k){hide();if(k==='boot'&&current!=='boot')bootReturn=current;last=current;current=k;pressed.clear();render();$('#stage').scrollTop=0;if(['media','boot'].includes(k))refreshUsb(true)}
function render(){
 clearInterval(interval);navbar();
 const pages={home,details,tools,favorites:()=>tools(true),guide,report,media:mediaPage,boot,settings};
 $('#stage').innerHTML=pages[current]?pages[current]():Object.hasOwn(tests,current)?testPage(current):group(Number(current.split(':')[1]));
 if(current==='details'&&scan&&!imported)interval=setInterval(async()=>{try{let r=await api('metrics');if($('#metrics'))$('#metrics').innerHTML=meter(r)}catch{clearInterval(interval)}},3000);
}
async function act(a,b){
 const [op,n,m]=a.split(':');
 if(['home','details','tools','favorites','guide','media','report','boot','settings','pixels','keyboard','audio','group'].includes(op))return go(a);
 if(op==='search'){go('tools');$('#query').focus()}
 if(op==='fav'){let k=a.slice(4);favorites=favorites.includes(k)?favorites.filter(x=>x!==k):[...favorites,k];savePref('fav',favorites);$('#results').innerHTML=listTools($('#query').value,current==='favorites')}
 if(op==='emptyFav'){favorites=[];savePref('fav',[]);toast('Favoris effacés')}
 if(op==='scan')return runScan();
 if(op==='close')hide();
 if(op==='return')go(bootReturn);
 if(op==='importPanel')return importPanel(+n);
 if(op==='upload')return uploadImage(+n);
 if(op==='iso'){bootIndex=+n;iso(+n)}
 if(op==='alliso')chooser();
 if(op==='reload'){await refreshUsb(true);toast('Catalogue actualisé')}
 if(op==='hash'){
  const output=$('#hash'+m);b.disabled=true;output.textContent='Calcul en lecture seule…';
  try{output.textContent=await api('usbHash',{identity:usbState.selected?.identity||'',file:media[n].files[m].file})}catch(e){output.textContent=e.message}finally{b.disabled=false}
 }
 if(op==='tool')modal(natives[n],'<p>L’utilitaire du système va s’ouvrir séparément. Il peut permettre des modifications. Vérifiez le disque et la sauvegarde avant toute écriture.</p><div class="actions tpad">'+btn('launch:'+n,'Ouvrir cet outil','play','primary')+btn('close','Annuler')+'</div>');
 if(op==='launch'){hide();await api('tool',{id:n});toast('Ouverture demandée.')}
 if(op==='sym'){chosen=+n;question=guides[n][0];reply='';render()}
 if(op==='symReport'){draft.symptom=[draft.symptom,guides[chosen][0]].filter(Boolean).join('\n');go('report')}
 if(op==='models')return models();
 if(op==='ask')return ask();
 if(op==='before'){before=structuredClone(scan);toast('État initial mémorisé. Actualisez le bilan après intervention.')}
 if(op==='startPixels')return pixels();
 if(op==='tone')return tone(+n);
 if(op==='manual'){manual[tests[n]]=['Anomalie observée','Conforme','Non testé'][+m];go('report')}
 if(op==='print'){$('#paper').innerHTML=printable();window.print()}
 if(op==='export')exportCase();
 if(op==='import'&&!busy)$('#import').click();
 if(op==='mail')modal('Brouillon à relire','<textarea rows="9" id="mail">'+esc('Bonjour,\n\nVoici le bilan de votre appareil'+(draft.ref?' (dossier '+draft.ref+')':'')+'.\n\n'+draft.notes+(estimate()?'\n\nEstimation indicative : '+euros(estimate()):'')+'\n\nS.O.S INFO LUDO')+'</textarea><p class="muted">Aucun envoi. Copiez le texte et joignez le PDF si nécessaire.</p>'+btn('copy','Copier','report','primary')+btn('eml','Fichier .eml','report'));
 if(op==='eml'){
  const payload=new TextEncoder().encode($('#mail').value.replace(/\r?\n/g,'\r\n'));
  let raw='';for(const byte of payload)raw+=String.fromCharCode(byte);
  const body=btoa(raw).match(/.{1,76}/g)||[];
  download('Rapport-SOS-Info-Ludo.eml',['X-Unsent: 1','Subject: S.O.S INFO LUDO - Rapport intervention','MIME-Version: 1.0','Content-Type: text/plain; charset=UTF-8','Content-Transfer-Encoding: base64','',...body,''].join('\r\n'),'message/rfc822');
 }
 if(op==='copy'){await navigator.clipboard.writeText($('#mail').value);hide();toast('Texte copié')}
 if(op==='reset'&&confirm('Effacer les données du dossier en mémoire et commencer une nouvelle intervention ?')){
  if(busy)return toast('Attendez la fin du relevé.');
  for(let k in draft)draft[k]='';draft.ref=nextRef();scan=before=null;imported=false;manual={};chosen=-1;question=reply='';$('#paper').innerHTML='';go('home')
 }
 if(op==='full'){if(document.fullscreenElement)await document.exitFullscreen();else await document.documentElement.requestFullscreen()}
 if(op==='quit')modal('Fermer la session ?','<p>Le dossier non exporté sera perdu. Le PC restera allumé.</p><div class="actions tpad">'+btn('export','Exporter JSON','report')+btn('shutdown','Fermer LUDO TechBoot','exit','danger')+'</div>');
 if(op==='shutdown'){await api('quit');quit=true;clearInterval(interval);hide();document.body.innerHTML='<div class="wait"><h2>Session terminée</h2><p>Vous pouvez fermer cette fenêtre.</p></div>';window.close()}
}
document.addEventListener('click',e=>{if(quit)return;if(e.target.id==='test')return pixels();const b=e.target.closest('[data-action]');if(b)act(b.dataset.action,b).catch(error)});
document.addEventListener('input',e=>{
 let f=e.target;if(f.id==='query')$('#results').innerHTML=listTools(f.value,current==='favorites');
 if(f.id==='question')question=f.value;if(f.id==='model')model=f.value;
 if(f.dataset.field){draft[f.dataset.field]=f.type==='number'&&f.value!==''?String(Math.min(1000000,Math.max(0,+f.value))):f.value;if(f.dataset.field==='ref')$('#qrBlock').innerHTML=qrBlock();$('#amount').textContent=euros(estimate())}
});
document.addEventListener('change',e=>{if(e.target.id==='import')loadCase(e.target.files[0])});
document.addEventListener('keydown',e=>{
 if(quit||$('#modal').open)return;
 if(testIndex>=0){if(e.key==='Escape'){testIndex=4;pixels()}else if(['Enter',' '].includes(e.key))pixels();return}
 if(current==='keyboard'&&e.key!=='Escape'){
  if(!['Tab','Enter'].includes(e.key))e.preventDefault();
  pressed.add(e.code);$('#key').textContent=e.code;$('#keys').textContent=pressed.size+' touches distinctes';return;
 }
 if(current==='boot'){
  if(['ArrowDown','ArrowUp','Enter','F3','Escape'].includes(e.key))e.preventDefault();
  if(e.key==='Escape')return go(bootReturn);
  if(e.key==='F3')return chooser();
  if(e.key==='Enter')return e.target.closest?.('[data-action=return]')?go(bootReturn):iso(bootIndex);
  if(['ArrowDown','ArrowUp'].includes(e.key)){
    bootIndex=(bootIndex+(e.key==='ArrowDown'?1:media.length-1))%media.length;
    document.querySelectorAll('[data-boot]').forEach((el,i)=>el.classList.toggle('hover',i===bootIndex));
    $('[data-boot="'+bootIndex+'"]').focus()
  }
  return
 }
 if(e.ctrlKey&&e.key.toLowerCase()==='k'){e.preventDefault();act('search')}
 if(e.key==='Escape'&&current!=='home')go('home');
});
async function start(){
 try{
  info=await api('info');media=emptyUsbGroups();$('.search i').outerHTML=ico('search');
  if(location.hash==='#boot')current='boot';render();
  setInterval(()=>{if(!quit)api('ping').catch(()=>toast('Session locale interrompue. Exportez votre dossier avant de fermer.'))},20000)
 }catch(e){$('#stage').innerHTML='<div class="wait"><h2>Ouvrez LudoTechBoot.exe</h2><p>Le fichier HTML seul ne peut pas accéder au matériel.</p></div>'}
}
start();



