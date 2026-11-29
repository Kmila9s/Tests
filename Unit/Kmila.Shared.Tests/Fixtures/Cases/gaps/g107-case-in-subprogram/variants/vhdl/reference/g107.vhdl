-- G107: case dentro de una función y de un procedimiento con elecciones constantes
-- y literales hexadecimales.
library ieee;
use ieee.std_logic_1164.all;

entity g107 is
  port (f : out integer; p : out integer; op_o : out std_logic_vector(3 downto 0));
end entity;

architecture sim of g107 is
  constant OP_ADD : std_logic_vector(3 downto 0) := "0001";
  constant OP_SUB : std_logic_vector(3 downto 0) := "0010";
  signal op : std_logic_vector(3 downto 0) := "0000";

  function decode(o : std_logic_vector(3 downto 0)) return integer is
  begin
    case o is
      when OP_ADD => return 1;
      when OP_SUB => return 2;
      when x"F" => return 15;
      when others => return 0;
    end case;
  end function;

  procedure decode_p(o : in std_logic_vector(3 downto 0); signal r : out integer) is
  begin
    case o is
      when OP_ADD => r <= 10;
      when x"2" => r <= 20;
      when "1111" => r <= 150;
      when others => r <= 0;
    end case;
  end procedure;
begin
  op_o <= op;
  process
  begin
    for i in 0 to 3 loop
      case i is
        when 0 => op <= "0000";
        when 1 => op <= OP_ADD;
        when 2 => op <= OP_SUB;
        when others => op <= x"F";
      end case;
      wait for 1 ns;
    end loop;
    wait;
  end process;

  process (op)
  begin
    f <= decode(op);
    decode_p(op, p);
  end process;
end architecture;
