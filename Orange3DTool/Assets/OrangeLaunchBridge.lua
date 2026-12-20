-- Owned one-shot launcher bridge. Never approves Java mods or bypasses game checks.
local finished=false
local sessionKind=nil
local captureNonce=nil
local captureEndpoint=nil
local scoped=getModStorage~=nil
local storage=nil
if scoped then
    local ok,result=pcall(getModStorage,'OrangeLauncherSession')
    if ok then storage=result end
end
local requestName='OrangeLauncherSession.request.txt'
local function requestReader()
    if scoped then return storage and storage:reader(requestName) end
    return getFileReader(requestName,false)
end
local function write(name,value)
    local out
    if scoped then out=storage and storage:writer(name) else out=getFileWriter(name,true,false) end
    if not out then error('bridge file unavailable') end
    local ok,reason=pcall(function() out:write(value) end)
    out:close()
    if not ok then error(reason) end
end
local function status(value) pcall(write,'OrangeLauncherSession.status.txt',value..'\n') end
local function safe(value,limit)
    return type(value)=='string' and #value<=limit and not value:find('[%z\1-\31\127]')
end
local function segment(value)
    return safe(value,256) and value~='' and value~='.' and value~='..' and not value:find('[\\/:]')
end
-- Modern server requests have three empty account fields. The launcher's Java
-- component detaches this empty table before filling it from the child input.
local legacyLogin=false
local login=nil
local function prepareLogin()
    if legacyLogin then return end
    local reader=requestReader()
    if not reader then return end
    local fields={}
    for i=1,12 do fields[i]=reader:readLine() end
    local extra=reader:readLine();reader:close()
    local stamp=tonumber(fields[3]);local now=getTimestamp()
    if fields[1]~='ORANGE1' or fields[4]~='server' or extra or not stamp or stamp>now or now-stamp>600 or
       not safe(fields[2],32) or #fields[2]~=32 or not fields[2]:match('^[a-f0-9]+$') or
       fields[9]~='' or fields[10]~='' or fields[11]~='' then return end
    login={nonce=fields[2],host=fields[7],port=fields[8],relay=fields[12]}
    OZLSessionLogin=login
end
pcall(prepareLogin)
-- Vanilla applies the last recognized option row. Read the effective value and
-- append an override, never truncate the player's unrelated mod settings.
local function savedBuddyOrder()
    local reader=getFileReader('ModOptions.ini',true)
    if not reader then error('mod options unavailable') end
    local value=nil;local bytes=0;local count=0
    local ok,reason=pcall(function()
        while true do
            local line=reader:readLine()
            if line==nil then break end
            bytes=bytes+#line+2
            count=count+1
            if bytes>1048576 or count>16384 then error('mod options too large') end
            local setting=line:match('^tickbox|ZombieBuddy|autoFixModOrder|([^|]+)')
            if setting=='true' or setting=='false' then value=setting end
        end
    end)
    reader:close()
    if not ok then error(reason) end
    return value,count>0
end
local function persistBuddyOrder()
    local value,hasRows=savedBuddyOrder()
    if value=='false' then return end
    local out=getFileWriter('ModOptions.ini',true,true)
    if not out then error('mod options writer unavailable') end
    local wrote=pcall(function() out:write((hasRows and '\r\n' or '')..'tickbox|ZombieBuddy|autoFixModOrder|false\r\n') end)
    local closed=pcall(function() out:close() end)
    if not wrote or not closed or savedBuddyOrder()~='false' then error('mod options persistence not confirmed') end
end
local function serverOrder()
    if not ZombieBuddy or not ZombieBuddy.setAutoFixModOrder then return end
    local synced=pcall(function()
        local api=PZAPI and PZAPI.ModOptions
        local options=api and api.getOptions and api:getOptions('ZombieBuddy')
        local option=options and options.getOption and options:getOption('autoFixModOrder')
        -- Direct connect can precede Buddy's Lua settings registration. Keep the
        -- saved override for ResetLua even when there is no UI option to update.
        if option and option.setValue then option:setValue(false) end
        -- 42.23 scopes a mod's own file calls. The launcher prepared the
        -- vanilla option on process submission, including when Buddy registers later.
        if not scoped then persistBuddyOrder() end
    end)
    if not synced then print('[OZL] Buddy saved order option unavailable; runtime preference will still be attempted.') end
    local ordered=pcall(function() ZombieBuddy.setAutoFixModOrder(false) end)
    if not ordered then print('[OZL] Buddy order preference unavailable; original game connection continues.') end
end
local inputNonce=nil
local function inputRequired()
    local reader=requestReader()
    if not reader then return end
    local protocol=reader:readLine();local nonce=reader:readLine();local timestamp=tonumber(reader:readLine());reader:close()
    local now=getTimestamp()
    if protocol=='ORANGE1' and safe(nonce,32) and #nonce==32 and nonce:match('^[a-f0-9]+$') and timestamp and now>=timestamp and now-timestamp<=600 and inputNonce~=nonce then
        inputNonce=nonce;print('[OZL-STARTUP] input-required '..nonce)
    end
end
local function tick()
    if finished then return end
    local menu=MainScreen and MainScreen.instance
    if not menu or not menu.isVisible or not menu:isVisible() or (menu.delay and menu.delay>0) then return end
    if menu.termsOfServiceDialog and menu.termsOfServiceDialog:isVisible() then inputRequired();return end
    local credentials=login
    if OZLSessionLogin==login then OZLSessionLogin=nil end
    login=nil
    local reader=requestReader()
    if not reader then finished=true;return end
    local lines={}
    for i=1,12 do lines[i]=reader:readLine() end
    local excess=reader:readLine();reader:close()
    finished=true
    if lines[1]==nil then return end
    local scrubbed=pcall(function()
        write(requestName,'')
        local remaining=requestReader()
        if remaining then
            local first=remaining:readLine();remaining:close()
            if first~=nil then error('request cleanup not confirmed') end
        end
    end)
    if not scrubbed then status('failed-request-cleanup');return end
    local timestamp=tonumber(lines[3]);local now=getTimestamp()
    local valid=lines[1]=='ORANGE1' and safe(lines[2],32) and #lines[2]==32 and lines[2]:match('^[a-f0-9]+$') and timestamp and now>=timestamp and now-timestamp<=600 and not excess
    for i=4,12 do valid=valid and safe(lines[i],(i==10 or i==11) and 4096 or 1024) end
    if not valid then status('expired-or-invalid-request');return end
    local ok=false
    if lines[4]=='normal' then
        print('[OZL-STARTUP] menu-ready '..lines[2])
        status('menu-ready')
    elseif lines[4]=='save' and segment(lines[5]) and segment(lines[6]) and lines[5]~='Multiplayer' and MainScreen.continueLatestSave then
        sessionKind='save'
        status('submitted-save')
        ok=pcall(MainScreen.continueLatestSave,lines[5],lines[6])
        if not ok then sessionKind=nil;status('failed-save-manual-entry-required') end
        print('[OZL-STARTUP] '..(ok and 'target-submitted ' or 'target-failed ')..lines[2])
    elseif lines[4]=='server' and safe(lines[7],256) and lines[7]~='' and tonumber(lines[8]) and tonumber(lines[8])>=1 and tonumber(lines[8])<=65535 and (lines[12]=='0' or lines[12]=='1') then
        if not legacyLogin then
            if not credentials or credentials.ready~=true or credentials.nonce~=lines[2] or
               credentials.host~=lines[7] or credentials.port~=lines[8] or credentials.relay~=lines[12] or
               lines[9]~='' or lines[10]~='' or lines[11]~='' or not safe(credentials.user,1024) or
               not safe(credentials.userPassword,4096) or not safe(credentials.serverPassword,4096) then
                status('failed-server-manual-entry-required');return
            end
            lines[9],lines[10],lines[11]=credentials.user,credentials.userPassword,credentials.serverPassword
            credentials.user,credentials.userPassword,credentials.serverPassword=nil,nil,nil
        end
        if lines[9]=='' then status('failed-server-manual-entry-required');return end
        -- Original Buddy preference: do not pin local core IDs ahead of the server list.
        -- This API persists that order preference, but does not approve JARs or disable checksums.
        serverOrder()
        sessionKind='server'
        captureNonce=lines[2]
        captureEndpoint=lines[7]..':'..lines[8]
        status('submitted-server')
        ok=pcall(function()
            -- Native connect hides previousScreen; its MainScreen parent must stay visible.
            ConnectToServer.instance:connect(menu.bottomPanel,'',lines[9],lines[10],lines[7],'',lines[8],lines[11],lines[12]=='1',true,1)
        end)
        if not ok then sessionKind=nil;status('failed-server-manual-entry-required') end
        print('[OZL-STARTUP] '..(ok and 'target-submitted ' or 'target-failed ')..lines[2])
    else status('invalid-target-manual-entry-required') end
    lines=nil
end
Events.OnTick.Add(tick)
if Events.OnTickEvenPaused and Events.OnTickEvenPaused.Add then Events.OnTickEvenPaused.Add(tick) end
-- Observe the original Required event only; vanilla confirmation remains untouched.
if Events.OnServerWorkshopItems and Events.OnServerWorkshopItems.Add then
    Events.OnServerWorkshopItems.Add(function(kind,items)
        if kind~='Required' or sessionKind~='server' or not captureNonce then return end
        pcall(function()
            local count=items:size()
            if type(count)~='number' or count<1 or count>2000 or count~=math.floor(count) then return end
            local rows={'ORANGE_WORKSHOP_1',captureNonce,captureEndpoint,tostring(count)}
            local seen={}
            for i=1,count do
                local id=items:get(i-1)
                if type(id)~='string' or #id>20 or not id:match('^[1-9][0-9]*$') or seen[id] then return end
                seen[id]=true;rows[#rows+1]=id
            end
            rows[#rows+1]='END'
            local record=table.concat(rows,'\n')..'\n'
            if #record<=65536 then write('OrangeLauncherWorkshop.txt',record) end
        end)
    end)
end
Events.OnMainMenuEnter.Add(tick)
-- OnTick does not run in the main menu; its initial delay ends after menu entry.
Events.OnRenderTick.Add(tick)
Events.OnConnected.Add(function()
    sessionKind=nil
end)
local function connectionFailed()
    if sessionKind=='server' then status('connection-failed');sessionKind=nil end
end
Events.OnConnectFailed.Add(connectionFailed)
Events.OnDisconnect.Add(connectionFailed)
Events.OnConnectionStateChanged.Add(function(state)
    if state=='Disconnected' or state=='Failed' or state=='ClientVersionMismatch' then connectionFailed() end
end)
