<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform"
                xmlns:msxsl="urn:schemas-microsoft-com:xslt" exclude-result-prefixes="msxsl">
  <xsl:output method="xml" encoding="utf-8" indent="yes" />
  <xsl:variable name="type" select="'ArchPrecept.Contracts.Application.Messaging.IntegrationMessageDelivery'" />
  <xsl:variable name="members">
    <member name="M:{$type}.Deconstruct(System.Guid@,System.String@)">
      <summary>依序取出訊息識別碼與分割鍵，保留原本的傳遞參數。</summary>
      <param name="MessageId">輸出呼叫端提供的訊息識別碼。</param>
      <param name="PartitionKey">輸出分割鍵。未指定時為 <see langword="null"/>。</param>
    </member>
    <member name="M:{$type}.Equals({$type})">
      <summary>比較兩筆傳遞參數的訊息識別碼與分割鍵。</summary>
      <param name="other">要比較的傳遞參數，可為 <see langword="null"/>。</param>
      <returns>對方存在且兩個欄位都相同時為 <see langword="true"/>。分割鍵區分大小寫。</returns>
      <remarks>同一訊息改用不同分割鍵時，兩筆參數不相等。請依訊息識別碼與接收端的去重政策判斷重複交付。</remarks>
    </member>
    <member name="M:{$type}.Equals(System.Object)">
      <summary>判斷物件是否代表相同的傳遞參數。</summary>
      <param name="obj">要比較的物件，可為 <see langword="null"/>。</param>
      <returns>物件是 <c>IntegrationMessageDelivery</c> 且訊息識別碼與分割鍵都相同時為 <see langword="true"/>。</returns>
    </member>
    <member name="M:{$type}.GetHashCode">
      <summary>取得傳遞參數在雜湊集合中使用的雜湊碼。</summary>
      <returns>相等的傳遞參數會得到相同的雜湊碼。不同的參數也可能產生相同的值。</returns>
      <remarks>雜湊碼不保證跨程序穩定。跨重試識別訊息時請保留原本的 <c>MessageId</c>。</remarks>
    </member>
    <member name="M:{$type}.ToString">
      <summary>產生供偵錯閱讀的傳遞參數文字。</summary>
      <returns>包含型別名稱、訊息識別碼與分割鍵的文字。</returns>
      <remarks>寫入日誌前請確認分割鍵可公開。傳輸與儲存應使用明確的欄位與序列化格式。</remarks>
    </member>
    <member name="M:{$type}.op_Equality({$type},{$type})">
      <summary>判斷兩筆可為空值的傳遞參數是否相等。</summary>
      <param name="left">左側的傳遞參數。</param>
      <param name="right">右側的傳遞參數。</param>
      <returns>兩者都是 <see langword="null"/>，或兩者的訊息識別碼與分割鍵都相同時為 <see langword="true"/>。</returns>
    </member>
    <member name="M:{$type}.op_Inequality({$type},{$type})">
      <summary>判斷兩筆可為空值的傳遞參數是否不同。</summary>
      <param name="left">左側的傳遞參數。</param>
      <param name="right">右側的傳遞參數。</param>
      <returns>只有一方是 <see langword="null"/>，或雙方都有值但訊息識別碼或分割鍵不同時為 <see langword="true"/>。</returns>
    </member>
  </xsl:variable>

  <!-- 只更新這些成員，避免增量建置重複附加同一個 ID。 -->
  <xsl:template match="/doc">
    <doc>
      <xsl:copy-of select="assembly" />
      <members>
        <xsl:copy-of select="members/member[not(@name = msxsl:node-set($members)/member/@name)]" />
        <xsl:copy-of select="$members" />
      </members>
    </doc>
  </xsl:template>
</xsl:stylesheet>
