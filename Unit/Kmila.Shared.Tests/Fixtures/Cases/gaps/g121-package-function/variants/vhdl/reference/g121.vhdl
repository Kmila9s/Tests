-- G121: una función de un package body (aquí en el mismo archivo); GHDL da n = 8.
package pk3 is
  function twice(x : integer) return integer;
end package;
package body pk3 is
  function twice(x : integer) return integer is
  begin
    return 2 * x;
  end function;
end package body;
use work.pk3.all;
entity t3 is end entity;
architecture sim of t3 is
  signal n : integer := 0;
begin
  process begin n <= twice(4); wait; end process;
end architecture;
