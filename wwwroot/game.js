var API="/api/game";
var myId="";
var myName="";
var pollTimer=null;
var lobbyPoll=null;
var selectedCard=null;
var selectedTarget=null;
var joined=false;

function showError(msg){
    console.error(msg);
    alert("ОШИБКА: "+msg);
    var d=document.createElement("div");
    d.style.cssText="position:fixed;top:10px;left:10px;right:10px;background:#e74c3c;color:#fff;padding:14px;border-radius:8px;z-index:99999;font-size:14px;text-align:center;font-weight:bold;box-shadow:0 4px 12px rgba(0,0,0,0.5)";
    d.textContent="ОШИБКА: "+msg;
    document.body.appendChild(d);
    setTimeout(function(){d.remove()},6000);
}
function showDebug(msg,color){
    console.log(msg);
    var el=document.getElementById("server-debug");
    if(el){el.style.display="block";el.style.color=color||"#0f0";el.textContent=msg;}
}

function checkServer(){
    showDebug("Проверяем сервер...","#f0c040");
    fetch(API+"/lobby").then(function(r){
        if(!r.ok) throw new Error("Сервер вернул "+r.status);
        return r.json();
    }).then(function(d){
        showDebug("Сервер OK. Фаза: "+d.phase+". Игроков: "+d.players.length,"#0f0");
        updateLobby(d);
    }).catch(function(e){showError("Сервер недоступен: "+e.message);});
}

function startLobbyPolling(){if(lobbyPoll)clearInterval(lobbyPoll);lobbyPoll=setInterval(fetchLobby,2000);fetchLobby();}
function fetchLobby(){
    fetch(API+"/lobby").then(function(r){
        if(!r.ok) throw new Error("HTTP "+r.status);
        return r.json();
    }).then(function(d){
        updateLobby(d);
        if(joined && d.phase!=="WaitingForPlayers"){
            document.getElementById("login-screen").style.display="none";
            document.getElementById("game-screen").style.display="block";
            if(lobbyPoll)clearInterval(lobbyPoll);
            startPolling();
        }
    }).catch(function(e){
        document.getElementById("player-list").innerHTML="<li style='color:red;'>Ошибка связи</li>";
        document.getElementById("lobby-status").innerHTML="<p style='color:red;'>Нет связи с сервером</p>";
    });
}

function updateLobby(d){
    document.getElementById("player-list").innerHTML=d.players.length===0?"<li style='color:#aaa;'>Пока никого</li>":d.players.map(function(p){return "<li><b>"+p.name+"</b></li>";}).join("");
    var s=document.getElementById("lobby-status");
    var info="";
    if(d.phase==="InProgress")info="Игра идёт! Игроков: "+d.players.length;
    else if(d.phase==="Finished")info="Игра завершена. Сыграно: "+d.totalGames;
    else info="Ожидание игроков... ("+d.players.length+"/6)";
    s.innerHTML="<p style='font-weight:bold;color:"+(d.phase==="InProgress"?"#f0c040":"#aaa")+"'>"+info+"</p>";
    document.getElementById("start-btn").style.display=(d.players.length>=2&&d.phase==="WaitingForPlayers")?"inline-block":"none";
    document.getElementById("games-count").textContent="Всего игр: "+d.totalGames;
}
startLobbyPolling();
checkServer();

function joinGame(){
    var name=document.getElementById("playerId").value.trim();
    if(!name)return showError("Введите имя");
    myId="p_"+Date.now()+"_"+Math.random().toString(36).substr(2,5);
    myName=name;
    showDebug("Входим: "+myName+"...","#f0c040");
    fetch(API+"/join",{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify({playerId:myId,playerName:myName})})
    .then(function(r){if(!r.ok)return r.text().then(function(t){throw new Error(t);});joined=true;showDebug("Вход OK!","#0f0");return fetch(API+"/state?playerId="+myId);})
    .then(function(r){return r&&r.json();})
    .then(function(s){if(s&&s.phase!=="WaitingForPlayers"){document.getElementById("login-screen").style.display="none";document.getElementById("game-screen").style.display="block";if(lobbyPoll)clearInterval(lobbyPoll);startPolling();}})
    .catch(function(e){showError(e.message);});
}

function startGame(){
    fetch(API+"/start",{method:"POST"}).then(function(r){if(!r.ok)return r.text().then(function(t){throw new Error(t);});showDebug("Игра началась!","#0f0");document.getElementById("login-screen").style.display="none";document.getElementById("game-screen").style.display="block";if(lobbyPoll)clearInterval(lobbyPoll);startPolling();}).catch(function(e){showError(e.message);});
}

function showLobby(){
    if(pollTimer)clearInterval(pollTimer);
    document.getElementById("game-screen").style.display="none";
    document.getElementById("finish-screen").style.display="none";
    document.getElementById("login-screen").style.display="block";
    startLobbyPolling();
}

function startPolling(){if(pollTimer)clearInterval(pollTimer);fetchState();pollTimer=setInterval(fetchState,1500);}
function fetchState(){
    fetch(API+"/state?playerId="+myId).then(function(r){return r.json()}).then(function(s){
        if(s.phase==="Finished")showFinish(s);else renderState(s);
    }).catch(function(e){showError("Ошибка получения состояния: "+e.message);});
}

function renderState(s){
    document.getElementById("deck-count").textContent=s.deckCount;
    document.getElementById("trump").textContent=cardToDisplay(s.trumpCard);
    var st=s.currentAttackerId===myId?"Ваш ход":s.currentDefenderId===myId?"Вы защищаетесь":"Ожидание...";
    document.getElementById("status").textContent=st;
    renderOpponents(s);renderTable(s);
    document.getElementById("my-name").textContent=myName+" ("+s.myHand.length+" карт)";
    renderHand(s.myHand);renderActions(s);
}

function renderOpponents(s){
    document.getElementById("opponents-area").innerHTML=s.players.filter(function(p){return p.id!==myId}).map(function(p){
        var c="opponent";if(p.isAttacker)c+=" active";if(p.isDefender)c+=" active";
        return "<div class='"+c+"'><div class='name'>"+p.name+" "+(p.isAttacker?"ATK":"")+(p.isDefender?"DEF":"")+"</div><div class='count'>Карт: "+p.cardCount+"</div></div>";
    }).join("");
}
function renderTable(s){
    document.getElementById("table").innerHTML=s.table.length===0?"<div style='color:#aaa;padding:20px;'>Стол пуст</div>":s.table.map(function(t){
        if(t.isBeaten)return "<div class='table-pair'><span class='card "+getCardClass(t.card)+"'><span class='rank'>"+t.card.rank+"</span><span class='suit'>"+t.card.symbol+"</span></span><span class='arrow'>X</span><span class='card "+getCardClass(t.beatenBy)+"'><span class='rank'>"+t.beatenBy.rank+"</span><span class='suit'>"+t.beatenBy.symbol+"</span></span></div>";
        else return "<div class='table-pair'><span class='card "+getCardClass(t.card)+" target-card' onclick='pickTarget(this,\""+t.card.suit+"\",\""+t.card.rank+"\")'><span class='rank'>"+t.card.rank+"</span><span class='suit'>"+t.card.symbol+"</span></span></div>";
    }).join("");
}
function renderHand(h){
    document.getElementById("my-hand").innerHTML=h.length===0?"<div style='color:#aaa;'>Нет карт</div>":h.map(function(c){
        return "<div class='card "+getCardClass(c)+"' onclick='pickCard(this,\""+c.suit+"\",\""+c.rank+"\")'><span class='rank'>"+c.rank+"</span><span class='suit'>"+c.symbol+"</span></div>";
    }).join("");
}
function renderActions(s){
    var h="";
    if(s.currentAttackerId===myId){h+="<button onclick='doAttack()'>Сходить</button><button onclick='doFinishAttack()'>Бито</button>";}
    if(s.currentDefenderId===myId){h+="<button onclick='doDefend()'>Отбить</button><button onclick='doTake()'>Взять</button>";}
    if(myId!==s.currentDefenderId&&myId!==s.currentAttackerId&&s.table.length>0){h+="<button onclick='doAttack()'>Подкинуть</button>";}
    h+="<button onclick='showLobby()' style='background:#555;color:#ccc;font-size:12px;'>В лобби</button>";
    document.getElementById("actions").innerHTML=h;
}
function pickCard(el,suit,rank){
    var cards=document.querySelectorAll("#my-hand .card");
    var alreadySelected=el.classList.contains("selected");
    if(alreadySelected){el.classList.remove("selected");selectedCard=null;}
    else{cards.forEach(function(c){c.classList.remove("selected")});el.classList.add("selected");selectedCard={suit:suit,rank:rank};}
}
function pickTarget(el,suit,rank){
    document.querySelectorAll(".target-card").forEach(function(c){c.classList.remove("target-selected")});
    el.classList.add("target-selected");
    selectedTarget={suit:suit,rank:rank};
}
function doAttack(){if(!selectedCard)return showError("Выберите карту");fetch(API+"/attack",{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify({playerId:myId,card:selectedCard})}).then(function(r){if(!r.ok)return r.text().then(function(t){throw new Error(t)});selectedCard=null;fetchState();}).catch(function(e){showError(e.message);});}
function doDefend(){
    if(!selectedCard)return showError("Выберите свою карту для защиты");
    if(!selectedTarget)return showError("Выберите карту на столе, которую хотите отбить");
    fetch(API+"/defend",{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify({playerId:myId,targetCard:selectedTarget,defendCard:selectedCard})}).then(function(r){if(!r.ok)return r.text().then(function(t){throw new Error(t)});selectedCard=null;selectedTarget=null;fetchState();}).catch(function(e){showError(e.message);});
}
function doTake(){fetch(API+"/take",{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify({playerId:myId})}).then(function(r){if(!r.ok)return r.text().then(function(t){throw new Error(t)});fetchState();}).catch(function(e){showError(e.message);});}
function doFinishAttack(){fetch(API+"/finishattack",{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify({playerId:myId})}).then(function(r){if(!r.ok)return r.text().then(function(t){throw new Error(t)});fetchState();}).catch(function(e){showError(e.message);});}
function showFinish(s){
    document.getElementById("game-screen").style.display="none";
    document.getElementById("finish-screen").style.display="flex";
    var msg="Игра окончена!";
    if(s.finishedPlayers&&s.finishedPlayers.length>0){
        var rankList=s.finishedPlayers.map(function(id,idx){
            var p=s.players.find(function(x){return x.id===id});
            var name=p?p.name:id;
            if(idx===0)return "Победитель: "+name;
            if(idx===s.finishedPlayers.length-1)return "Дурак: "+name;
            return (idx+1)+" место: "+name;
        });
        msg=rankList.join("<br>");
    }
    document.getElementById("finish-message").innerHTML=msg;
}
function resetGame(){fetch(API+"/reset",{method:"POST"}).then(function(){document.getElementById("finish-screen").style.display="none";document.getElementById("login-screen").style.display="block";if(pollTimer)clearInterval(pollTimer);joined=false;startLobbyPolling()}).catch(function(e){showError(e.message);});}
function cardToDisplay(c){if(!c)return"-";return c.rank+(c.symbol||"?");}
function getCardClass(c){return(c.suit==="Hearts"||c.suit==="Diamonds")?"red":"black";}