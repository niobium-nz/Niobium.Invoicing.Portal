// The old Portal used unscoped shared browser-token keys and hardcoded PROD.
// Before the shared authenticator restores anything, bind those keys to the
// public deployment/registered app context. Do not inspect or transfer tokens.
export function prepareIdentityCache(context) {
    const contextKey = 'niobium.portal.identity-context';
    if (localStorage.getItem(contextKey) !== context) {
        for (const key of ['idToken', 'accessToken', 'resourceTokens']) {
            localStorage.removeItem(key);
        }
        localStorage.setItem(contextKey, context);
    }
}
