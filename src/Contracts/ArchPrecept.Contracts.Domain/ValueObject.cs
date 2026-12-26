namespace ArchPrecept.Contracts.Domain;

/// <summary>
/// 將型別標記為值物件，讓分析器能辨識這個角色。值物件依內容判斷是否相等，不需要實體識別碼。
/// </summary>
/// <remarks>例如兩個價格的金額與幣別都相同，就應視為相同的價格。
/// 實作者須維持內容不變，並定義相等性比較。可使用 C# record，但仍須確認成員本身是否可變。
/// ArchPrecept 另要求值物件只引用基本型別或其他值物件，避免直接持有領域實體。
/// 單靠標記介面無法保證整個物件及其成員都不可變，也無法驗證所有領域設計規則。</remarks>
public interface IValueObject
{
    // 標記介面，無方法定義
    // 主要用於識別值物件及啟用靜態程式碼分析
}

/// <summary>
/// 先比對兩個值物件的實際型別，再依序比較衍生類別提供的各個值。
/// </summary>
/// <remarks>衍生類別須提供穩定、非 null 且至少一個相等性元件。基底不防止可變欄位，
/// 不複製元件，集合元件依其自己的 Equals 行為比較。請勿在雜湊集合使用期間改變相等性元件。</remarks>
public abstract class ValueObject : IValueObject
{
    /// <summary>初始化由衍生類別提供相等性元件的值物件。</summary>
    protected ValueObject() { }

    /// <summary>
    /// 比較目前值物件與另一個物件的型別及相等性元件是否一致。
    /// </summary>
    /// <param name="obj">要比較的物件。</param>
    /// <returns>兩個物件為相同值物件時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    public override bool Equals(object? obj)
    {
        if (obj == null || obj.GetType() != GetType())
        {
            return false;
        }

        var other = (ValueObject)obj;
        return GetEqualityComponents().SequenceEqual(other.GetEqualityComponents());
    }

    /// <summary>
    /// 取得用於比較值物件相等性的有序元件。
    /// </summary>
    /// <returns>用於相等性比較的元件序列。</returns>
    /// <remarks>順序有意義；序列及各元件須非 null，且至少一項，才能供此基底的 GetHashCode 使用。</remarks>
    public abstract IEnumerable<object> GetEqualityComponents();

    /// <summary>
    /// 依相等性元件計算值物件的雜湊碼。
    /// </summary>
    /// <returns>值物件的雜湊碼。</returns>
    /// <exception cref="InvalidOperationException">相等性元件序列為空。</exception>
    /// <exception cref="NullReferenceException">相等性元件包含 null。</exception>
    /// <remarks>雜湊以元件雜湊的 XOR 計算，碰撞仍需由 Equals 判斷，不作持久化識別碼。</remarks>
    public override int GetHashCode()
    {
        return GetEqualityComponents()
               .Select(x => x.GetHashCode())
               .Aggregate((x, y) => x ^ y);
    }

    /// <summary>
    /// 比較兩個值物件是否相等。
    /// </summary>
    /// <param name="a">第一個值物件。</param>
    /// <param name="b">第二個值物件。</param>
    /// <returns>兩個值物件相等時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    public static bool operator ==(ValueObject a, ValueObject b)
    {
        if (ReferenceEquals(a, null) && ReferenceEquals(b, null))
        {
            return true;
        }

        if (ReferenceEquals(a, null) || ReferenceEquals(b, null))
        {
            return false;
        }

        return a.Equals(b);
    }

    /// <summary>
    /// 比較兩個值物件是否不相等。
    /// </summary>
    /// <param name="a">第一個值物件。</param>
    /// <param name="b">第二個值物件。</param>
    /// <returns>兩個值物件不相等時為 <see langword="true" />；否則為 <see langword="false" />。</returns>
    public static bool operator !=(ValueObject a, ValueObject b)
    {
        return !(a == b);
    }
}
