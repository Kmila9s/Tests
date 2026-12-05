-- G128: identificadores que contienen «function» (entidad y señal), con una función real.
library ieee;
use ieee.std_logic_1164.all;
entity s9_inline_function is
end entity;
architecture sim of s9_inline_function is
  function first_one(v : std_logic_vector(3 downto 0)) return integer is
  begin
    for i in 0 to 3 loop
      if v(i) = '1' then
        return i;
      end if;
    end loop;
    return 4;
  end function;
  signal my_function_in : std_logic_vector(3 downto 0) := "0000";
  signal function_out : integer range 0 to 4 := 0;
begin
  function_out <= first_one(my_function_in);
  process
  begin
    wait for 1 ns;
    my_function_in <= "0100";
    wait for 1 ns;
    my_function_in <= "0011";
    wait;
  end process;
end architecture;
