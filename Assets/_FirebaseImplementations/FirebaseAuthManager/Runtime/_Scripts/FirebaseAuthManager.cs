#if UNITY_WEBGL//  && !UNITY_EDITOR
// WebGL player: the Firebase Unity SDK is not available, so Auth runs over the Identity Toolkit REST API
// (see Rest/FirebaseRestCore). Same public API as the SDK based implementation below.
using System;
using System.Collections;
using UnityEngine;
using Yaguar.DB;
using Yaguar.FirebaseRest;

namespace Yaguar.Auth
{
    public class FirebaseAuthManager : MonoBehaviour
    {
        public static FirebaseAuthManager Instance { get { return mInstance; } }
        static FirebaseAuthManager mInstance = null;
        public bool webPlayerOnly;

        [SerializeField] GameObject firebaseDBManager;

        public class UserDataInDatabase
        {
            public string username;
            public string email;
            public string uid;
        }

        #region Events
        public event Action<string, string, string> OnFirebaseAuthenticated;
        public event Action OnTokenUpdated;
        public event Action OnSignedOut;
        public event Action<bool> OnSignUp;
        public event Action<bool> OnLogin;
        public event Action<bool> OnResetPassword;
        #endregion

        private void Awake()
        {
            if (Instance != null)
            {
                UnityEngine.Debug.LogError($"There should be only one {nameof(FirebaseAuthManager)} in the Scene!. Destroying...");
                Destroy(gameObject);
                return;
            }

            mInstance = this;
            DontDestroyOnLoad(this.gameObject);
        }

        void Start()
        {
            FirebaseRestSession.SessionInvalidated += OnSessionInvalidated;
            StartCoroutine(RestoreSession()); 
            
            if(webPlayerOnly)
            {
                Debug.Log("#AuthStateChanged webPlayerOnly");
                Invoke("Delayed", 2);
            }
        }
        void Delayed()
        {
            Debug.Log("#AuthStateChanged webPlayerOnly");
            OnTokenUpdated?.Invoke();
        }
         

        // The SDK reports the persisted user (or its absence) through StateChanged once the listeners are registered.
        IEnumerator RestoreSession()
        {
            yield return null;
            yield return null;
            // A web page that embeds the player (web/client) gives its own signed in user: it wins over the stored one
            if (FirebaseRestHostSession.TryAdopt())
            {
                // The stored user data may belong to someone else: authenticate the given user before loading
                string uid = FirebaseRestSession.Uid;
                DB().LoadUserData(uid, (username, email, loadedUid) => {
                    OnFirebaseAuthenticated?.Invoke(username ?? "", string.IsNullOrEmpty(email) ? FirebaseRestSession.Email : email, uid);
                    OnTokenUpdated?.Invoke();
                });
            }
            else if (FirebaseRestSession.Restore())
            {
                Debug.Log("#Firebase REST session restored: " + FirebaseRestSession.Uid);
                OnTokenUpdated?.Invoke();
            }
            else
                OnSignedOut?.Invoke();
#if UNITY_EDITOR
            // The SDK restores its own user a bit later
            yield return new WaitForSeconds(3);
            CheckSdkSession();
#endif
        }

#if UNITY_EDITOR
        // In the Unity editor only the auth is REST: the database, storage and functions are the ones of the Firebase
        // SDK (the REST ones are only compiled into the WebGL player), and they write with the session of the SDK.
        // So every sign in / sign up / sign out over REST is done in the SDK too, with the same user; otherwise the
        // writes go with another user (or none) and the database refuses them
        static void SignInSdk(string email, string password)
        {
            Firebase.Auth.FirebaseAuth.DefaultInstance.SignInWithEmailAndPasswordAsync(email, password).ContinueWith(task => {
                if (task.IsFaulted || task.IsCanceled)
                    Debug.LogError("#Editor: the Firebase SDK could not sign in (the writes to the database will fail): " + task.Exception?.GetBaseException().Message);
                else
                    Debug.Log("#Editor: Firebase SDK signed in as " + task.Result.User.UserId);
            });
        }

        static void SignOutSdk()
        {
            Firebase.Auth.FirebaseAuth.DefaultInstance.SignOut();
        }

        static void CheckSdkSession()
        {
            if (!FirebaseRestSession.IsSignedIn) return;
            string sdkUid = Firebase.Auth.FirebaseAuth.DefaultInstance.CurrentUser?.UserId;
            if (sdkUid != FirebaseRestSession.Uid)
                Debug.LogError("#Editor: the session of the Firebase SDK (" + (sdkUid ?? "none") + ") is not the one of the app ("
                    + FirebaseRestSession.Uid + "): the writes to the database will be refused. Sign out and sign in again.");
        }
#endif

        void OnSessionInvalidated()
        {
            OnSignedOut?.Invoke();
        }

        private void OnDestroy()
        {
            FirebaseRestSession.SessionInvalidated -= OnSessionInvalidated;

            OnFirebaseAuthenticated = null;
            OnSignedOut = null;
            OnTokenUpdated = null;
        }

        IFirebaseDBManager DB()
        {
            return firebaseDBManager.GetComponent<IFirebaseDBManager>();
        }

        public void SignOut()
        {
            FirebaseRestSession.SignOut();
#if UNITY_EDITOR
            SignOutSdk();
#endif
            OnSignedOut?.Invoke();
        }

        public bool IsAnonymousUser()
        {
            return FirebaseRestSession.IsAnonymous;
        }

        public void SignInWithPlayGames(string authCode, System.Action<bool> callback)
        {
            Debug.LogWarning("#SignInWithPlayGames is not available in WebGL");
            callback(false);
        }

        public void LinkWithPlayGames(string username, string authCode, System.Action<bool> callback)
        {
            Debug.LogWarning("#LinkWithPlayGames is not available in WebGL");
            callback(false);
        }

        public async void SignInAnonymously()
        {
            try
            {
                await FirebaseRestSession.SignInAnonymouslyAsync();
            }
            catch (Exception e)
            {
                Debug.LogError("Error en login anónimo: " + e.Message);
                OnSignUp?.Invoke(false);
                return;
            }

            OnTokenUpdated?.Invoke();
            OnEmailSignedUp("", "", FirebaseRestSession.Uid);
            Debug.Log("Server: SignInAnonymously");
        }

        public async void LinkWithEmail(string username, string email, string password)
        {
            try
            {
                await FirebaseRestSession.LinkEmailAsync(email, password);
            }
            catch (Exception e)
            {
                Debug.LogError("Error al vincular email: " + e.Message);
                OnSignUp?.Invoke(false);
                return;
            }

            Debug.Log("Cuenta vinculada con email: " + email);
#if UNITY_EDITOR
            SignInSdk(email, password);
#endif
            OnEmailSignedUp(username, email, FirebaseRestSession.Uid);
        }

        public async void SignUpUserEmail(string username, string email, string password)
        {
            try
            {
                await FirebaseRestSession.SignUpWithEmailAsync(email, password);
            }
            catch (Exception e)
            {
                Debug.Log("ERROR: " + e.Message);
                OnSignUp?.Invoke(false);
                return;
            }
#if UNITY_EDITOR
            SignInSdk(email, password);
#endif

            OnTokenUpdated?.Invoke();
            OnEmailSignedUp(username, email, FirebaseRestSession.Uid);
            Debug.Log("Server: SignUpUserEmail");
        }

        void OnEmailSignedUp(string username, string email, string uid)
        {
            OnFirebaseAuthenticated?.Invoke(username, email, uid);
            print("Signed Up localId: " + uid);
            UserDataInDatabase udata = new UserDataInDatabase();
            udata.username = username;
            udata.email = email;
            udata.uid = uid;
            DB().SaveUserToServer(udata);
            OnSignUp?.Invoke(true);
        }

        public async void LoginUserByEmail(string email, string password)
        {
            try
            {
                await FirebaseRestSession.SignInWithEmailAsync(email, password);
            }
            catch (Exception e)
            {
                Debug.LogError("SignInWithEmail encountered an error: " + e.Message);
                OnLogin?.Invoke(false);
                return;
            }
#if UNITY_EDITOR
            SignInSdk(email, password);
#endif

            OnTokenUpdated?.Invoke();
            OnLogin?.Invoke(true);
            DB().LoadUserData(FirebaseRestSession.Uid, OnFirebaseAuthenticated);
            Debug.Log("Server: LoginUserByEmail");
        }

        public async void PasswordReset(string email)
        {
            try
            {
                await FirebaseRestSession.SendPasswordResetAsync(email);
            }
            catch (Exception e)
            {
                Debug.LogError("SendPasswordReset encountered an error: " + e.Message);
                OnResetPassword?.Invoke(false);
                return;
            }

            Debug.Log("Email reseted: " + email);
            OnResetPassword?.Invoke(true);
        }
    }
}
#else
using UnityEngine;
using System;
using Firebase.Extensions;
using Firebase.Auth;
using Yaguar.DB;
using System.Threading.Tasks;
using Firebase.Extensions;

namespace Yaguar.Auth
{
    public class FirebaseAuthManager : MonoBehaviour
    {
        public bool webPlayerOnly;
        public static FirebaseAuthManager Instance { get { return mInstance; } }
        static FirebaseAuthManager mInstance = null;

        [SerializeField] GameObject firebaseDBManager;

        FirebaseAuth _auth;
        FirebaseUser _user;

        public class UserDataInDatabase
        {
            public string username;
            public string email;
            public string uid;
        }

        public FirebaseUser User()
        {
            return _user;
        }
        public FirebaseAuth Auth()
        {
            return _auth;
        }

        int verifyTokenCount;
        int verifyTokenMaxCount = 5;

        #region Events
        public event Action<string, string, string> OnFirebaseAuthenticated;
        public event Action OnTokenUpdated;
        public event Action OnSignedOut;
        public event Action<bool> OnSignUp;
        public event Action<bool> OnLogin;
        public event Action<bool> OnResetPassword;
        #endregion

        private void Awake()
        {
            if (Instance != null)
            {
                UnityEngine.Debug.LogError($"There should be only one {nameof(FirebaseAuthManager)} in the Scene!. Destroying...");
                Destroy(gameObject);
                return;
            }

            mInstance = this;
            DontDestroyOnLoad(this.gameObject);
        }

        void Start()
        {
            //var taskScheduler = TaskScheduler.FromCurrentSynchronizationContext();
            Firebase.FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                var dependencyStatus = task.Result;
                if (dependencyStatus == Firebase.DependencyStatus.Available)
                {
                    Debug.Log("#Firebase Ready");
                    _auth = FirebaseAuth.GetAuth(Firebase.FirebaseApp.DefaultInstance);
                    _auth.StateChanged += AuthStateChanged;
                    //AuthStateChanged(this, null);
                }
                else
                {
                    UnityEngine.Debug.LogError(System.String.Format(
                      "Could not resolve all Firebase dependencies: {0}", dependencyStatus));
                    // Firebase Unity SDK is not safe to use here.
                }
            });

        }

        void AuthStateChanged(object sender, System.EventArgs eventArgs)
        {
            if(webPlayerOnly)
            {
                Debug.Log("#AuthStateChanged webPlayerOnly");
                OnTokenUpdated?.Invoke();
                return;
            }
            Debug.Log("#AuthStateChanged");
            if (_auth.CurrentUser != _user)
            {
                bool signedIn = _user != _auth.CurrentUser && _auth.CurrentUser != null
                    && _auth.CurrentUser.IsValid();
                if (!signedIn && _user != null)
                {
                    OnSignedOut?.Invoke();
                    Debug.Log("Signed out " + _user.UserId);
                }
                _user = _auth.CurrentUser;
                if (signedIn)
                {
                    Debug.Log("Signed in " + _user.UserId);
                    // The SDK restores its own persisted user, that may not be the one the app has stored (ex: the
                    // app kept another account in PlayerPrefs): this user signs the writes, so the app takes it
                    AnnounceSignedInUser(_user.UserId);
                }
            }
            else if (_auth.CurrentUser == null || _auth.CurrentUser.IsValid())
            {
                OnSignedOut?.Invoke();
            }
        }

        // Loads the data of the user signed in the SDK and authenticates it in the app, then the token is updated.
        // Without data in the database (ex: it is signing up now, and that flow saves and announces it) only the token
        void AnnounceSignedInUser(string userId)
        {
            firebaseDBManager.GetComponent<IFirebaseDBManager>().LoadUserData(userId, (username, email, uid) => {
                if (_user == null || _user.UserId != userId)
                    return; // another user signed in meanwhile
                if (!string.IsNullOrEmpty(uid))
                    OnFirebaseAuthenticated?.Invoke(username ?? "", string.IsNullOrEmpty(email) ? _user.Email : email, userId);
                OnTokenUpdated?.Invoke();
            });
        }

        private void OnDestroy()
        {
            if (_auth != null)
                _auth.StateChanged -= AuthStateChanged;
            _auth = null;

            OnFirebaseAuthenticated = null;
            OnSignedOut = null;
            OnTokenUpdated = null;
        }

        public void SignOut()
        {
            _auth?.SignOut();
        }

        public bool IsAnonymousUser() {
            return FirebaseAuth.DefaultInstance.CurrentUser.IsAnonymous;
        }

        public void SignInWithPlayGames(string authCode, System.Action<bool> callback)
        {
            Debug.Log("#SignInWithPlayGames:  " + authCode);
            Firebase.Auth.Credential credential = Firebase.Auth.PlayGamesAuthProvider.GetCredential(authCode);
            _auth.SignInAndRetrieveDataWithCredentialAsync(credential).ContinueWithOnMainThread(task => {
                if (task.IsCanceled)
                {
                    Debug.Log("SignInAndRetrieveDataWithCredentialAsync was canceled.");
                    callback(false);
                    return;
                }
                if (task.IsFaulted)
                {
                    Debug.Log("SignInAndRetrieveDataWithCredentialAsync encountered an error: " + task.Exception);
                    callback(false);
                    return;
                }

                Firebase.Auth.AuthResult result = task.Result;
                Debug.LogFormat("User signed in successfully: {0} ({1})",
                    result.User.DisplayName, result.User.UserId);

                OnSignedUpWithPlayGames(result.User.DisplayName, result.User.UserId, callback);                             
            });
        }

        public void LinkWithPlayGames(string username, string authCode, System.Action<bool> callback) { 
            Debug.Log("#LinkWithPlayGames:  " + authCode);
            Firebase.Auth.Credential credential = Firebase.Auth.PlayGamesAuthProvider.GetCredential(authCode);
            _user.LinkWithCredentialAsync(credential).ContinueWithOnMainThread(task => {
                if (task.IsCanceled) {
                    Debug.Log("LinkWithPlayGames was canceled.");
                    callback(false);
                    return;
                }
                if (task.IsFaulted) {
                    Debug.Log("LinkWithPlayGames encountered an error: " + task.Exception);
                    callback(false);
                    return;
                }

                Firebase.Auth.AuthResult result = task.Result;
                Debug.LogFormat("User signed in successfully: {0} ({1})",
                    username, result.User.UserId);

                OnSignedUpWithPlayGames(username, result.User.UserId, callback);

            });                                      
        }

        void OnSignedUpWithPlayGames(string displayName, string userId, System.Action<bool> callback) {
            IFirebaseDBManager dBManager = firebaseDBManager.GetComponent<IFirebaseDBManager>();

            dBManager.GetInstance().LoadUserData(userId, (username, email, uid) => {
                Debug.Log("#CheckUserExist callback uid: " + uid);
                if (uid != "" && uid.Length > 1) {
                    Debug.Log("# uid!=void");
                    OnFirebaseAuthenticated.Invoke(username, email, uid);
                    callback(true);
                } else {
                    Debug.Log("# uid==void");
                    OnFirebaseAuthenticated?.Invoke(displayName, email, userId);
                    print("Signed Up localId GooglePlay: " + userId);
                    UserDataInDatabase udata = new UserDataInDatabase();
                    udata.username = displayName;
                    udata.email = email;
                    udata.uid = userId;
                    dBManager.GetInstance().SaveUserToServer(udata);
                    //GetServerTime();
                    callback(true);
                    OnSignUp?.Invoke(true);
                }
            });
        }

        public void SignInAnonymously() {
            _auth.SignInAnonymouslyAsync().ContinueWithOnMainThread(task => {
                if (task.IsCanceled || task.IsFaulted) {
                    Debug.LogError("Error en login anónimo: " + task.Exception);
                    OnSignUp?.Invoke(false);
                    return;
                }
                // Firebase user has been created.
                Firebase.Auth.AuthResult result = task.Result;
                Debug.LogFormat("Firebase user created successfully: {0} ({1})",
                    result.User.DisplayName, result.User.UserId);

                OnFirebaseAuthenticated?.Invoke("", "", result.User.UserId);
                print("Signed Up localId: " + result.User.UserId);
                UserDataInDatabase udata = new UserDataInDatabase();
                udata.username = "";
                udata.email = "";
                udata.uid = result.User.UserId;
                firebaseDBManager.GetComponent<IFirebaseDBManager>().SaveUserToServer(udata);
                //GetServerTime();
                OnSignUp?.Invoke(true);
            });

            Debug.Log("Server: SignInAnonymously");
        }

        public void LinkWithEmail(string username, string email, string password) {
            Credential credential = EmailAuthProvider.GetCredential(email, password);

            _user.LinkWithCredentialAsync(credential).ContinueWithOnMainThread(task => {
                if (task.IsCanceled || task.IsFaulted) {
                    Debug.LogError("Error al vincular email: " + task.Exception);
                    OnSignUp?.Invoke(false);
                    return;
                }
                Firebase.Auth.AuthResult result = task.Result;
                //FirebaseUser newUser = task.Result;
                Debug.Log("Cuenta vinculada con email: " + result.User.Email);

                OnEmailSignedUp(username, email, result.User.UserId);
            });
        }
        public void SignUpUserEmail(string username, string email, string password)
        {
            _auth.CreateUserWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task => {
                if (task.IsCanceled || task.IsFaulted)
                {
                    Debug.Log("ERROR: " + task.Exception);
                    OnSignUp?.Invoke(false);
                    return;
                }

                // Firebase user has been created.
                Firebase.Auth.AuthResult result = task.Result;
                Debug.LogFormat("Firebase user created successfully: {0} ({1})",
                    result.User.DisplayName, result.User.UserId);

                OnEmailSignedUp(username, email, result.User.UserId);
            });
            Debug.Log("Server: SignUpUserEmail");
        }

        void OnEmailSignedUp(string username, string email, string uid) {
            OnFirebaseAuthenticated?.Invoke(username, email, uid);
            print("Signed Up localId: " + uid);
            UserDataInDatabase udata = new UserDataInDatabase();
            udata.username = username;
            udata.email = email;
            udata.uid = uid;
            firebaseDBManager.GetComponent<IFirebaseDBManager>().SaveUserToServer(udata);
            //GetServerTime();
            OnSignUp?.Invoke(true);
        }
        public void LoginUserByEmail(string email, string password)
        {
            _auth.SignInWithEmailAndPasswordAsync(email, password).ContinueWithOnMainThread(task => {
                if (task.IsCanceled || task.IsFaulted)
                {
                    Debug.LogError("SignInWithEmailAndPasswordAsync encountered an error: " + task.Exception);
                    OnLogin?.Invoke(false);
                    return;
                }

                Firebase.Auth.AuthResult result = task.Result;
                Debug.LogFormat("User signed in successfully: {0} ({1})",
                    result.User.DisplayName, result.User.UserId);
                OnLogin?.Invoke(true);
                firebaseDBManager.GetComponent<IFirebaseDBManager>().LoadUserData(result.User.UserId, OnFirebaseAuthenticated);
                
            });
            Debug.Log("Server: LoginUserByEmail");
        }

        public void PasswordReset(string email)
        {
            _auth.SendPasswordResetEmailAsync(email).ContinueWithOnMainThread(task => {
                if (task.IsCanceled || task.IsFaulted)
                {
                    Debug.LogError("SendPasswordResetEmailAsync encountered an error: " + task.Exception);
                    OnResetPassword?.Invoke(false);
                    return;
                }

                Debug.Log("Email reseted: " + email);
                OnResetPassword?.Invoke(true);
            });
            Debug.Log("Server: PasswordReset");
        }
    }
}

#endif
