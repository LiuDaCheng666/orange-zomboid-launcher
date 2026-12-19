// A one-configuration native host for suites which test individual service actions.
// Keep wire messages available for envelope checks. The service mocks receive the
// same inner actions as the native controller, including delayed completion paths.
function connectConfigurationHost() {
  const service = window.fixtureService = window.chrome.webview;
  const configuration = {id:'launcher', name:'启动器配置', kind:'builtin', available:true, versionId:'steam', version:'42'};
  const version = {id:'steam', name:'当前 Steam 安装', installed:true, version:'42'};
  const pending = new Map();
  window.wireMessages = [];
  let receive;
  window.chrome.webview = {
    addEventListener(event, listener) {
      receive = listener;
      service.addEventListener(event, message => {
        const response = message.data;
        const owner = pending.get(response.id);
        if (!owner) return listener(message);
        pending.delete(response.id);
        if (!response.ok) return listener(message);
        const data = owner.action === 'status'
          ? {...response.data, configurationId:owner.id, configurationName:configuration.name}
          : response.data;
        listener({data:{...response, data:{configurationId:owner.id, data}}});
      });
    },
    postMessage(message) {
      wireMessages.push(structuredClone(message));
      const {id, action, payload} = message;
      if (action === 'launchConfigurations' || action === 'versionList') {
        sent.push(message);
        const data = action === 'launchConfigurations'
          ? {selectedId:configuration.id, configurations:[configuration], selected:configuration}
          : {selectedId:version.id, versions:[version]};
        queueMicrotask(() => receive({data:{id, ok:true, data:structuredClone(data)}}));
        return;
      }
      if (action !== 'configurationRequest') return service.postMessage(message);
      if (payload.id !== configuration.id || !payload.action || !payload.payload)
        throw Error('Unexpected configuration request ' + JSON.stringify(message));
      pending.set(id, payload);
      service.postMessage({id, action:payload.action, payload:payload.payload});
    }
  };
}

// A single init script guarantees that both layers exist before app.js starts.
module.exports = function initConfigurationFixture(page, createService, options) {
  return page.addInitScript({content:'(' + createService.toString() + ')(' + JSON.stringify(options) +
    ');\n(' + connectConfigurationHost.toString() + ')();'});
};
